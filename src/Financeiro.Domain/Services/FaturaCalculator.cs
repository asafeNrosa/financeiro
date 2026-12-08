using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Services;

/// <summary>Fatura em que uma compra no crédito entra (D-09).</summary>
/// <param name="FaturaReferencia">Primeiro dia do mês em que a fatura fecha.</param>
/// <param name="FaturaVencimento">Data em que a fatura vence.</param>
public readonly record struct FaturaDaCompra(DateOnly FaturaReferencia, DateOnly FaturaVencimento);

/// <summary>
/// RN-08, B-11 e PA-10: calcula a fatura de referência e o vencimento de uma compra no crédito
/// de um cartão com dias de fechamento e vencimento cadastrados.
/// <list type="bullet">
/// <item>Compra até o dia de fechamento (inclusive) entra na fatura que fecha no mês da compra;
/// depois dele, na fatura do mês seguinte.</item>
/// <item>A fatura vence no mesmo mês do fechamento se o dia de vencimento for maior que o de
/// fechamento; se for menor ou igual, vence no mês seguinte.</item>
/// <item>Dia maior que o último dia do mês vale para o último dia daquele mês (B-11).</item>
/// </list>
/// </summary>
public static class FaturaCalculator
{
    public static FaturaDaCompra Calcular(DateOnly dataCompra, int diaFechamento, int diaVencimento)
    {
        Guard.DiaDoMes(diaFechamento, nameof(diaFechamento));
        Guard.DiaDoMes(diaVencimento, nameof(diaVencimento));

        var mesDaCompra = new DateOnly(dataCompra.Year, dataCompra.Month, 1);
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
