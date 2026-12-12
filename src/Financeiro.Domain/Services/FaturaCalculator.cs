using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Services;

/// <summary>Fatura em que uma compra no crédito entra (D-09).</summary>
/// <param name="FaturaReferencia">Primeiro dia do mês em que a fatura fecha.</param>
/// <param name="FaturaVencimento">Data em que a fatura vence.</param>
public readonly record struct FaturaDaCompra(DateOnly FaturaReferencia, DateOnly FaturaVencimento);

/// <summary>
/// RN-08, B-11 e PA-10: calcula a fatura de referência e o vencimento de uma compra no crédito
/// de um cartão.
/// <list type="bullet">
/// <item>Compra até o dia de fechamento (inclusive) entra na fatura que fecha no mês da compra;
/// depois dele, na fatura do mês seguinte.</item>
/// <item>A fatura vence no mesmo mês do fechamento se o dia de vencimento for maior que o de
/// fechamento; se for menor ou igual, vence no mês seguinte.</item>
/// <item>Dia maior que o último dia do mês vale para o último dia daquele mês (B-11).</item>
/// <item>Compatibilidade (RN-08, D-10, C-17): cartão sem os dois dias cadastrados considera a
/// compra paga no próprio mês do lançamento: vencimento = data da compra e referência = primeiro
/// dia do mês da compra.</item>
/// </list>
/// </summary>
public static class FaturaCalculator
{
    public static FaturaDaCompra Calcular(DateOnly dataCompra, int? diaFechamento, int? diaVencimento)
    {
        Guard.DiaDoMes(diaFechamento, nameof(diaFechamento));
        Guard.DiaDoMes(diaVencimento, nameof(diaVencimento));

        var mesDaCompra = new DateOnly(dataCompra.Year, dataCompra.Month, 1);

        if (diaFechamento is not { } fechamento || diaVencimento is not { } vencimento)
        {
            return new FaturaDaCompra(mesDaCompra, dataCompra);
        }

        return CalcularComDias(dataCompra, mesDaCompra, fechamento, vencimento);
    }

    /// <summary>
    /// D-41: data de fechamento da fatura de <paramref name="faturaReferencia"/> com os dias informados, com o ajuste de fim
    /// de mês da B-11. Sem os dois dias (compatibilidade, D-10), não há fechamento: devolve <c>null</c>.
    /// </summary>
    public static DateOnly? DataDeFechamento(DateOnly faturaReferencia, int? diaFechamento, int? diaVencimento)
    {
        Guard.DiaDoMes(diaFechamento, nameof(diaFechamento));
        Guard.DiaDoMes(diaVencimento, nameof(diaVencimento));
        Guard.PrimeiroDiaDoMes(faturaReferencia, nameof(faturaReferencia));

        return diaFechamento is { } fechamento && diaVencimento is not null
            ? DiaNoMes(faturaReferencia, fechamento)
            : null;
    }

    private static FaturaDaCompra CalcularComDias(
        DateOnly dataCompra, DateOnly mesDaCompra, int diaFechamento, int diaVencimento)
    {
        var fechamentoNoMesDaCompra = DiaNoMes(mesDaCompra, diaFechamento);

        var faturaReferencia = dataCompra <= fechamentoNoMesDaCompra
            ? mesDaCompra
            : mesDaCompra.AddMonths(1);

        var mesDoVencimento = diaVencimento > diaFechamento
            ? faturaReferencia
            : faturaReferencia.AddMonths(1);

        return new FaturaDaCompra(faturaReferencia, DiaNoMes(mesDoVencimento, diaVencimento));
    }

    /// <summary>B-11: o dia vale para o último dia do mês quando o mês é mais curto.</summary>
    private static DateOnly DiaNoMes(DateOnly primeiroDiaDoMes, int dia)
    {
        var ultimoDia = DateTime.DaysInMonth(primeiroDiaDoMes.Year, primeiroDiaDoMes.Month);
        return new DateOnly(primeiroDiaDoMes.Year, primeiroDiaDoMes.Month, Math.Min(dia, ultimoDia));
    }
}
