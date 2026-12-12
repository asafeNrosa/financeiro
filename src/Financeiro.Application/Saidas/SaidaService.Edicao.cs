using Financeiro.Application.Errors;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Saidas;

/// <summary>
/// RF-12 e B-06: editar e excluir saídas, únicas ou de série, com escopo "só esta" ou "esta e as próximas" (D-32, D-35).
/// </summary>
public sealed partial class SaidaService
{
    public const string NaoEncontradaMessage = "Saída não encontrada.";
    public const string EscopoSomenteEsta = "somente-esta";
    public const string EscopoEstaEProximas = "esta-e-proximas";

    private enum Escopo
    {
        SomenteEsta,
        EstaEProximas,
    }

    /// <summary>
    /// D-35: edita a saída <paramref name="id"/>. Saída única revalida o saldo sem contar a versão antiga (D-32);
    /// saída de série muda só categoria, descrição, valor e forma, nesta ocorrência ou nesta e nas seguintes,
    /// sem o <see cref="SaldoGuard"/> (PA-09). Devolve a saída como ficou.
    /// </summary>
    public async Task<SaidaResponse> EditarAsync(
        int id, string? escopo, SaidaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var saida = await ObterAsync(id, cancellationToken);
        var escopoLido = LerEscopo(escopo);

        if (request.EhSerie)
        {
            var erros = new Dictionary<string, string[]>();
            if (request.Recorrencia is not null)
            {
                erros["recorrencia"] = ["A recorrência não é alterada na edição."];
            }

            if (request.Parcelas is not null)
            {
                erros["parcelas"] = ["As parcelas não são alteradas na edição."];
            }

            LancarSeHouver(erros);
        }

        var descricao = ValidarCorpo(request);
        if (saida.SerieId is not null)
        {
            ValidarDataDaOcorrencia(request, saida);
        }

        var forma = request.Forma!.Value;
        var categoria = await categorias.GetByIdAsync(request.CategoriaId!.Value, cancellationToken);
        var cartao = forma == FormaPagamento.Credito
            ? await cartoes.GetByIdAsync(request.CartaoId!.Value, cancellationToken)
            : null;
        var cofrinho = forma == FormaPagamento.Cofrinho
            ? await cofrinhos.GetByIdAsync(request.CofrinhoId!.Value, cancellationToken)
            : null;
        ValidarReferencias(request, forma, categoria, cartao, cofrinho);

        if (saida.SerieId is { } serieId)
        {
            await EditarOcorrenciasAsync(saida, serieId, escopoLido, request, descricao, forma, categoria!, cartao, cofrinho, cancellationToken);
        }
        else
        {
            await EditarUnicaAsync(saida, request, descricao, forma, categoria!, cartao, cofrinho, cancellationToken);
        }

        return SaidaResponse.De(saida, ResponsavelResolver.Resolver(saida, cofrinho));
    }

    /// <summary>
    /// D-35: exclui a saída <paramref name="id"/>; nunca é bloqueado pelo saldo (D-32). Na série, "esta e as próximas"
    /// exclui esta e as seguintes, mantém as anteriores e desativa a série, numa única transação.
    /// </summary>
    public async Task ExcluirAsync(int id, string? escopo, CancellationToken cancellationToken = default)
    {
        var saida = await ObterAsync(id, cancellationToken);
        var escopoLido = LerEscopo(escopo);

        if (saida.SerieId is not { } serieId || escopoLido == Escopo.SomenteEsta)
        {
            await saidas.DeleteAsync(saida, cancellationToken);
            return;
        }

        var serie = await ObterSerieAsync(serieId, cancellationToken);
        var afetadas = await saidas.ListDaSerieAsync(serieId, saida.Data, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await saidas.DeleteRangeAsync(afetadas, token);

            // RN-18: série desativada não é estendida na virada de ano.
            serie.Desativar();
            await series.UpdateAsync(serie, token);
        }, cancellationToken);
    }

    private async Task EditarUnicaAsync(
        Saida saida,
        SaidaRequest request,
        string descricao,
        FormaPagamento forma,
        Categoria categoria,
        Cartao? cartao,
        Cofrinho? cofrinho,
        CancellationToken cancellationToken)
    {
        var data = request.Data!.Value;
        var novosDados = MontarSaida(
            request, descricao, forma, cartao, cofrinho, data, request.Vencimento, FaturaMantida(saida, data, forma, cartao));

        VerificarDesativadasTrocadas(saida, categoria, cartao, cofrinho);
        saida.ValidarEdicao(novosDados); // D-37: conta paga não vai para "A definir".

        // RN-19, D-32: revalida como na criação, com a versão antiga fora do cálculo (não conta duas vezes).
        SaldoGuard.ValidarSaida(
            novosDados, cofrinho, await MovimentosAsync(novosDados, cofrinho, cancellationToken, saidaIgnoradaId: saida.Id));

        saida.Editar(novosDados);
        await saidas.UpdateAsync(saida, cancellationToken);
    }

    private async Task EditarOcorrenciasAsync(
        Saida saida,
        int serieId,
        Escopo escopo,
        SaidaRequest request,
        string descricao,
        FormaPagamento forma,
        Categoria categoria,
        Cartao? cartao,
        Cofrinho? cofrinho,
        CancellationToken cancellationToken)
    {
        var serie = await ObterSerieAsync(serieId, cancellationToken);
        IReadOnlyList<Saida> afetadas = escopo == Escopo.SomenteEsta
            ? [saida]
            : await saidas.ListDaSerieAsync(serieId, saida.Data, cancellationToken);

        // Monta tudo antes de alterar qualquer coisa: um erro de validação não deixa nada pela metade.
        var edicoes = afetadas
            .Select(ocorrencia => (Ocorrencia: ocorrencia, NovosDados: MontarSaida(
                request, descricao, forma, cartao, cofrinho, ocorrencia.Data, ocorrencia.Vencimento,
                FaturaMantida(ocorrencia, ocorrencia.Data, forma, cartao))))
            .ToList();
        var novosDadosDaSerie = escopo == Escopo.EstaEProximas
            ? MontarDadosDaSerie(serie, request, descricao, forma, cartao, cofrinho)
            : null;

        VerificarDesativadasTrocadas(saida, categoria, cartao, cofrinho);

        // D-37: se qualquer ocorrência alcançada já está paga, "A definir" é recusado antes de alterar qualquer coisa.
        foreach (var (ocorrencia, novosDados) in edicoes)
        {
            ocorrencia.ValidarEdicao(novosDados);
        }

        // PA-09 e D-14: saída de série não passa pelo SaldoGuard, nem na edição.
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            foreach (var (ocorrencia, novosDados) in edicoes)
            {
                ocorrencia.Editar(novosDados);
            }

            await saidas.UpdateRangeAsync(afetadas, token);

            if (novosDadosDaSerie is not null)
            {
                serie.Editar(novosDadosDaSerie);
                await series.UpdateAsync(serie, token);
            }
        }, cancellationToken);
    }

    /// <summary>
    /// D-35 e B-13: a fatura gravada fica quando a compra continua no crédito, no mesmo cartão e na mesma data;
    /// senão, ela é recalculada (a própria compra mudou).
    /// </summary>
    private static FaturaDaCompra? FaturaMantida(Saida antiga, DateOnly novaData, FormaPagamento novaForma, Cartao? novoCartao) =>
        antiga.FormaPagamento == FormaPagamento.Credito
        && novaForma == FormaPagamento.Credito
        && antiga.CartaoId == novoCartao?.Id
        && antiga.Data == novaData
        && antiga.FaturaReferencia is { } referencia
        && antiga.FaturaVencimento is { } vencimento
            ? new FaturaDaCompra(referencia, vencimento)
            : null;

    /// <summary>D-35: os dados novos da série ("esta e as próximas"), com o tipo, o dia e as datas que ela já tem.</summary>
    private static SerieSaida MontarDadosDaSerie(
        SerieSaida serie, SaidaRequest request, string descricao, FormaPagamento forma, Cartao? cartao, Cofrinho? cofrinho) =>
        forma == FormaPagamento.Cofrinho
            ? SerieSaida.CriarPagaComCofrinho(
                serie.Tipo, descricao, request.CategoriaId!.Value, request.Valor!.Value, cofrinho!, request.PessoaCofrinho,
                serie.DiaVencimento, serie.DataInicio, serie.DataFim, serie.TotalParcelas)
            : SerieSaida.Criar(
                serie.Tipo, descricao, request.CategoriaId!.Value, request.Valor!.Value, forma,
                forma == FormaPagamento.Credito ? cartao!.Pessoa : request.Pessoa,
                cartao?.Id, serie.DiaVencimento, serie.DataInicio, serie.DataFim, serie.TotalParcelas);

    /// <summary>D-35: na saída de série, a data e o vencimento da ocorrência não mudam.</summary>
    private static void ValidarDataDaOcorrencia(SaidaRequest request, Saida ocorrencia)
    {
        var erros = new Dictionary<string, string[]>();
        if (request.Data != ocorrencia.Data)
        {
            erros["data"] = ["Na saída de série, a data não pode ser alterada."];
        }

        if (request.Vencimento != ocorrencia.Vencimento)
        {
            erros["vencimento"] = ["Na saída de série, o vencimento não pode ser alterado."];
        }

        LancarSeHouver(erros);
    }

    /// <summary>
    /// 422 (B-05, D-35): só quando a edição troca a categoria, o cartão ou o cofrinho por um desativado;
    /// manter o que já estava é aceito (B-04).
    /// </summary>
    private static void VerificarDesativadasTrocadas(Saida antiga, Categoria categoria, Cartao? cartao, Cofrinho? cofrinho)
    {
        if (!categoria.Ativa && categoria.Id != antiga.CategoriaId)
        {
            throw new BusinessRuleException(CategoriaDesativadaMessage);
        }

        if (cartao is { Ativo: false } && cartao.Id != antiga.CartaoId)
        {
            throw new BusinessRuleException(CartaoDesativadoMessage);
        }

        if (cofrinho is { Ativo: false } && cofrinho.Id != antiga.CofrinhoId)
        {
            throw new BusinessRuleException(CofrinhoDesativadoMessage);
        }
    }

    private static Escopo LerEscopo(string? escopo)
    {
        if (string.IsNullOrWhiteSpace(escopo) || string.Equals(escopo.Trim(), EscopoSomenteEsta, StringComparison.OrdinalIgnoreCase))
        {
            return Escopo.SomenteEsta;
        }

        if (string.Equals(escopo.Trim(), EscopoEstaEProximas, StringComparison.OrdinalIgnoreCase))
        {
            return Escopo.EstaEProximas;
        }

        throw new ValidationException("escopo", $"O escopo deve ser {EscopoSomenteEsta} ou {EscopoEstaEProximas}.");
    }

    private async Task<Saida> ObterAsync(int id, CancellationToken cancellationToken) =>
        await saidas.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException(NaoEncontradaMessage);

    private async Task<SerieSaida> ObterSerieAsync(int serieId, CancellationToken cancellationToken) =>
        await series.GetByIdAsync(serieId, cancellationToken)
        ?? throw new InvalidOperationException($"A série {serieId} da saída não existe.");
}
