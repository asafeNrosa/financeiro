using Financeiro.Domain.Entities;

namespace Financeiro.Domain.Services;

/// <summary>Total de entradas e total de saídas de um período (RF-15).</summary>
public sealed record TotaisDoPeriodo(decimal Entradas, decimal Saidas);

/// <summary>
/// RF-15 e D-42: soma as entradas e as saídas com data no período (as duas pontas inclusive).
/// Toda saída conta pela <see cref="Saida.Data"/>, em qualquer forma de pagamento: a compra no Crédito
/// pesa no mês da compra, e não no do vencimento da fatura, que é o critério do saldo (RN-08).
/// Depósito em cofrinho e transferência não entram (RN-03, RN-05).
/// Serviço puro: não lê relógio nem banco (C-30).
/// </summary>
public static class TotaisDoPeriodoCalculator
{
    /// <summary>
    /// RN-16 e D-43: com filtros, as entradas respondem só ao responsável (a pessoa da entrada, RN-14), e as saídas,
    /// a todos, com o mesmo critério do Comprometido (<see cref="PainelCalculator.FiltrarSaidas"/>).
    /// </summary>
    public static TotaisDoPeriodo Calcular(
        DateOnly de,
        DateOnly ate,
        IEnumerable<Entrada> entradas,
        IEnumerable<Saida> saidas,
        IEnumerable<Cofrinho> cofrinhos,
        FiltroPainel filtro)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        ArgumentNullException.ThrowIfNull(filtro);

        return new TotaisDoPeriodo(
            entradas
                .Where(e => filtro.Responsavel is null || e.Pessoa == filtro.Responsavel)
                .Where(e => e.Data >= de && e.Data <= ate)
                .Sum(e => e.Valor),
            SaidasDoPeriodo(de, ate, saidas, cofrinhos, filtro).Sum(s => s.Valor));
    }

    public static TotaisDoPeriodo Calcular(
        DateOnly de, DateOnly ate, IEnumerable<Entrada> entradas, IEnumerable<Saida> saidas) =>
        Calcular(de, ate, entradas, saidas, [], new FiltroPainel());

    /// <summary>
    /// D-42, D-43 e D-45: as saídas que formam o Total de saídas do período. O detalhamento por item
    /// (<see cref="DetalhamentoPorItemCalculator"/>) usa as mesmas, para a soma dele bater com o total.
    /// </summary>
    public static IEnumerable<Saida> SaidasDoPeriodo(
        DateOnly de, DateOnly ate, IEnumerable<Saida> saidas, IEnumerable<Cofrinho> cofrinhos, FiltroPainel filtro) =>
        PainelCalculator.FiltrarSaidas(saidas, cofrinhos, filtro).Where(s => s.Data >= de && s.Data <= ate);
}
