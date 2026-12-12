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

        return Calcular(
            de,
            ate,
            entradas.Where(e => filtro.Responsavel is null || e.Pessoa == filtro.Responsavel),
            PainelCalculator.FiltrarSaidas(saidas, cofrinhos, filtro));
    }

    public static TotaisDoPeriodo Calcular(
        DateOnly de, DateOnly ate, IEnumerable<Entrada> entradas, IEnumerable<Saida> saidas)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        ArgumentNullException.ThrowIfNull(saidas);

        return new TotaisDoPeriodo(
            entradas.Where(e => e.Data >= de && e.Data <= ate).Sum(e => e.Valor),
            saidas.Where(s => s.Data >= de && s.Data <= ate).Sum(s => s.Valor));
    }
}
