using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Cofrinhos;

/// <summary>RF-03 e B-04: listar, criar, editar, desativar, reativar e excluir cofrinhos, e calcular o saldo (D-27, D-67).</summary>
public sealed class CofrinhoService(ICofrinhoRepository repository)
{
    public const string NaoEncontradoMessage = "Cofrinho não encontrado.";
    public const string NomeRepetidoMessage = "Já existe um cofrinho com esse nome.";
    public const string TitularComLancamentosMessage =
        "O titular não pode ser trocado porque o cofrinho já tem lançamentos.";
    public const string ExcluirComLancamentosMessage =
        "O cofrinho tem lançamentos e não pode ser excluído. Você pode desativá-lo.";
    public const string ExcluirComSaldoMessage =
        "O cofrinho tem saldo e não pode ser excluído. Você pode desativá-lo.";

    public async Task<IReadOnlyList<CofrinhoResponse>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var cofrinhos = await repository.ListAsync(cancellationToken);
        return cofrinhos.Select(CofrinhoResponse.De).ToList();
    }

    public async Task<CofrinhoResponse> CriarAsync(CriarCofrinhoRequest request, CancellationToken cancellationToken = default)
    {
        ValidarObrigatorios(
            ("titular", request.Titular is null, "Informe o titular."),
            ("saldoInicial", request.SaldoInicial is null, "Informe o saldo inicial."),
            ("meta", request.Meta is null, "Informe a meta."));

        var cofrinho = Cofrinho.Criar(
            request.Nome, request.Titular!.Value, request.Objetivo, request.SaldoInicial!.Value, request.Meta!.Value);
        await GarantirNomeUnicoAsync(cofrinho.Nome, exceptId: null, cancellationToken);

        await GravarAsync(() => repository.AddAsync(cofrinho, cancellationToken));
        return CofrinhoResponse.De(cofrinho);
    }

    /// <summary>D-27: vale para cofrinho desativado; trocar o titular de cofrinho com lançamentos é recusado (422).</summary>
    public async Task<CofrinhoResponse> EditarAsync(int id, EditarCofrinhoRequest request, CancellationToken cancellationToken = default)
    {
        ValidarObrigatorios(
            ("titular", request.Titular is null, "Informe o titular."),
            ("meta", request.Meta is null, "Informe a meta."));

        var cofrinho = await ObterAsync(id, cancellationToken);
        var titularAnterior = cofrinho.Titular;
        cofrinho.Editar(request.Nome, request.Titular!.Value, request.Objetivo, request.Meta!.Value);

        if (cofrinho.Titular != titularAnterior && await TemLancamentosAsync(id, cancellationToken))
        {
            throw new BusinessRuleException(TitularComLancamentosMessage);
        }

        await GarantirNomeUnicoAsync(cofrinho.Nome, id, cancellationToken);

        await GravarAsync(() => repository.UpdateAsync(cofrinho, cancellationToken));
        return CofrinhoResponse.De(cofrinho);
    }

    /// <summary>B-04: só marca o cofrinho como inativo; os lançamentos continuam com ele.</summary>
    public async Task DesativarAsync(int id, CancellationToken cancellationToken = default)
    {
        var cofrinho = await ObterAsync(id, cancellationToken);
        if (!cofrinho.Ativo)
        {
            return;
        }

        cofrinho.Desativar();
        await repository.UpdateAsync(cofrinho, cancellationToken);
    }

    /// <summary>B-04 e CA-30: só marca o cofrinho como ativo; nenhum lançamento nem saldo muda (D-67).</summary>
    public async Task ReativarAsync(int id, CancellationToken cancellationToken = default)
    {
        var cofrinho = await ObterAsync(id, cancellationToken);
        if (cofrinho.Ativo)
        {
            return;
        }

        cofrinho.Reativar();
        await repository.UpdateAsync(cofrinho, cancellationToken);
    }

    /// <summary>
    /// B-04 e CA-11: cofrinho com lançamentos ou com saldo não é excluído (422, oferecendo desativar).
    /// Sem lançamentos, o saldo é o saldo inicial (RN-06).
    /// </summary>
    public async Task ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var cofrinho = await ObterAsync(id, cancellationToken);

        if (await TemLancamentosAsync(id, cancellationToken))
        {
            throw new BusinessRuleException(ExcluirComLancamentosMessage);
        }

        if (cofrinho.SaldoInicial != 0m)
        {
            throw new BusinessRuleException(ExcluirComSaldoMessage);
        }

        try
        {
            await repository.DeleteAsync(cofrinho, cancellationToken);
        }
        catch (ForeignKeyConstraintException)
        {
            // D-27: um lançamento gravado ao mesmo tempo; a chave estrangeira barra e a resposta é 422, não 500.
            throw new BusinessRuleException(ExcluirComLancamentosMessage);
        }
    }

    /// <summary>RN-06 e RN-07: saldo até a data (inclusive) e percentual da meta, pelo <see cref="SaldoCofrinhoCalculator"/>.</summary>
    public async Task<SaldoCofrinhoResponse> ObterSaldoAsync(int id, DateOnly? data, CancellationToken cancellationToken = default)
    {
        ValidarObrigatorios(("data", data is null, "Informe a data do saldo."));

        var cofrinho = await ObterAsync(id, cancellationToken);
        var depositos = await repository.ListDepositosAsync(id, cancellationToken);
        var saidas = await repository.ListSaidasAsync(id, cancellationToken);

        var saldo = SaldoCofrinhoCalculator.Calcular(cofrinho, depositos, saidas, data!.Value);
        return SaldoCofrinhoResponse.De(id, data.Value, saldo);
    }

    private async Task<Cofrinho> ObterAsync(int id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException(NaoEncontradoMessage);

    private async Task<bool> TemLancamentosAsync(int id, CancellationToken cancellationToken) =>
        (await repository.ListDepositosAsync(id, cancellationToken)).Count > 0
        || (await repository.ListSaidasAsync(id, cancellationToken)).Count > 0;

    private async Task GarantirNomeUnicoAsync(string nome, int? exceptId, CancellationToken cancellationToken)
    {
        if (await repository.NameExistsAsync(nome, exceptId, cancellationToken))
        {
            throw new BusinessRuleException(NomeRepetidoMessage);
        }
    }

    private static void ValidarObrigatorios(params (string Campo, bool Faltando, string Mensagem)[] campos)
    {
        var erros = campos.Where(c => c.Faltando).ToDictionary(c => c.Campo, c => new[] { c.Mensagem });
        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }

    /// <summary>D-27: a violação do índice único do nome (por exemplo, gravações simultâneas) vira 422, e não 500.</summary>
    private static async Task GravarAsync(Func<Task> gravar)
    {
        try
        {
            await gravar();
        }
        catch (UniqueConstraintException)
        {
            throw new BusinessRuleException(NomeRepetidoMessage);
        }
    }
}
