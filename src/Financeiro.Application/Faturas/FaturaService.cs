using System.Globalization;
using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Faturas;

/// <summary>
/// RF-18, RN-08, RN-17 e PA-12: listar as faturas de um cartão e marcar uma fatura como paga (T-29, D-41).
/// A fatura é calculada a partir das compras gravadas (D-09, D-11); só o pagamento é gravado, e ele não muda saldo nenhum.
/// </summary>
public sealed class FaturaService(
    ICartaoRepository cartoes,
    ICompraNoCreditoRepository compras,
    IFaturaPagamentoRepository pagamentos)
{
    public const string CartaoNaoEncontradoMessage = "O cartão informado não existe.";
    public const string FaturaSemComprasMessage = "Não há compras nesta fatura: não há o que pagar.";
    public const string PagamentoSimultaneoMessage =
        "A fatura acabou de ser paga por outra operação. Tente de novo.";
    public const string MesReferenciaInvalidoMessage =
        "Informe o mês de referência no formato AAAA-MM, com ano de 1 a 9999 e mês de 1 a 12.";
    public const string DataPagamentoObrigatoriaMessage = "Informe a data do pagamento.";

    /// <summary>D-41: faturas do cartão com referência no ano (e no mês, se informado); só os meses com compras.</summary>
    public async Task<IReadOnlyList<FaturaResponse>> ListarAsync(
        int cartaoId, int? ano, int? mes, CancellationToken cancellationToken = default)
    {
        var cartao = await ObterCartaoAsync(cartaoId, cancellationToken);

        var erros = new Dictionary<string, string[]>();
        if (ano is null)
        {
            erros["ano"] = ["Informe o ano."];
        }
        else if (ano is < 1 or > 9999)
        {
            erros["ano"] = ["O ano deve estar entre 1 e 9999."];
        }

        if (mes is < 1 or > 12)
        {
            erros["mes"] = ["O mês deve estar entre 1 e 12."];
        }

        LancarSeHouver(erros);

        var de = new DateOnly(ano!.Value, mes ?? 1, 1);
        var ate = new DateOnly(ano.Value, mes ?? 12, 1);
        var lista = await compras.ListComprasDoCartaoAsync(cartaoId, de, ate, cancellationToken);
        var pagas = (await pagamentos.ListAsync(cartaoId, de, ate, cancellationToken))
            .ToDictionary(p => p.MesReferencia);

        return lista
            .GroupBy(c => c.FaturaReferencia!.Value)
            .OrderBy(g => g.Key)
            .Select(g => Montar(cartao, g.Key, g.ToList(), pagas.GetValueOrDefault(g.Key)))
            .ToList();
    }

    /// <summary>
    /// D-41: grava o pagamento da fatura (ou corrige a data, se já estava paga) e devolve a fatura. Não muda saldo nenhum
    /// (D-11, D-12, PA-12): só tira o alerta (RN-17). Ordem dos erros: 404 do cartão, 400 do mês e do corpo, 422 sem compras.
    /// </summary>
    public async Task<FaturaResponse> PagarAsync(
        int cartaoId, string? mesReferencia, PagarFaturaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var cartao = await ObterCartaoAsync(cartaoId, cancellationToken);

        var erros = new Dictionary<string, string[]>();
        var referencia = LerMesReferencia(mesReferencia);
        if (referencia is null)
        {
            erros["mesReferencia"] = [MesReferenciaInvalidoMessage];
        }

        if (request.DataPagamento is null)
        {
            erros["dataPagamento"] = [DataPagamentoObrigatoriaMessage];
        }

        LancarSeHouver(erros);

        var comprasDaFatura = await compras.ListComprasDoCartaoAsync(cartaoId, referencia!.Value, referencia.Value, cancellationToken);
        if (comprasDaFatura.Count == 0)
        {
            throw new BusinessRuleException(FaturaSemComprasMessage);
        }

        var pagamento = await pagamentos.GetAsync(cartaoId, referencia.Value, cancellationToken);
        if (pagamento is null)
        {
            pagamento = FaturaPagamento.Criar(cartaoId, referencia.Value, request.DataPagamento!.Value);
            try
            {
                await pagamentos.AddAsync(pagamento, cancellationToken);
            }
            catch (UniqueConstraintException)
            {
                throw new BusinessRuleException(PagamentoSimultaneoMessage);
            }
        }
        else
        {
            pagamento.AlterarDataPagamento(request.DataPagamento!.Value);
            await pagamentos.UpdateAsync(pagamento, cancellationToken);
        }

        return Montar(cartao, referencia.Value, comprasDaFatura, pagamento);
    }

    /// <summary>
    /// D-41: total = soma dos valores; vencimento = o <c>FaturaVencimento</c> gravado mais cedo (B-13, D-11), nunca
    /// recalculado; fechamento = calculado com o dia atual do cartão (B-11). Cartão sem dias (D-10): os dois nulos.
    /// </summary>
    private static FaturaResponse Montar(
        Cartao cartao, DateOnly referencia, IReadOnlyList<Saida> comprasDaFatura, FaturaPagamento? pagamento)
    {
        var temDias = cartao.DiaFechamento is not null && cartao.DiaVencimento is not null;
        var vencimento = temDias
            ? comprasDaFatura.Where(c => c.FaturaVencimento is not null).Select(c => c.FaturaVencimento).Min()
            : null;

        return new FaturaResponse(
            cartao.Id,
            referencia,
            comprasDaFatura.Sum(c => c.Valor),
            FaturaCalculator.DataDeFechamento(referencia, cartao.DiaFechamento, cartao.DiaVencimento),
            vencimento,
            pagamento is not null,
            pagamento?.DataPagamento,
            comprasDaFatura.Select(CompraDaFaturaResponse.De).ToList());
    }

    /// <summary>D-41: <c>AAAA-MM</c>, ano de 1 a 9999 e mês de 1 a 12; devolve o primeiro dia do mês.</summary>
    private static DateOnly? LerMesReferencia(string? texto)
    {
        if (texto is not { Length: 7 } || texto[4] != '-'
            || !int.TryParse(texto.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var ano)
            || !int.TryParse(texto.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var mes)
            || ano is < 1 or > 9999
            || mes is < 1 or > 12)
        {
            return null;
        }

        return new DateOnly(ano, mes, 1);
    }

    private async Task<Cartao> ObterCartaoAsync(int cartaoId, CancellationToken cancellationToken) =>
        await cartoes.GetByIdAsync(cartaoId, cancellationToken) ?? throw new NotFoundException(CartaoNaoEncontradoMessage);

    private static void LancarSeHouver(Dictionary<string, string[]> erros)
    {
        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }
}
