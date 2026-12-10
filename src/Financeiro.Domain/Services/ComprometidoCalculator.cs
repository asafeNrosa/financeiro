using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>
/// RN-11 e CA-06: calcula o Comprometido na posição escolhida. O valor nunca é gravado (C-09, D-04).
/// <para>
/// Comprometido = saídas das categorias de dívida (Financiamento e Renegociações)
/// + faturas de cartão de crédito, de <b>meses posteriores</b> ao mês da posição, em qualquer ano
/// já gerado (C-28). Parcelas que continuam em anos seguintes entram.
/// </para>
/// <list type="bullet">
/// <item>A posição é uma data; vale o <b>mês</b> dela. Lançamentos do próprio mês da posição não
/// entram. "Fim de março" é qualquer data de março; "início do ano" é o último dia do ano anterior,
/// para que janeiro entre.</item>
/// <item>Saída no Crédito (de qualquer categoria) conta pelo mês do vencimento da fatura, mês em que
/// o dinheiro sai da conta (RN-08, D-11); sem <see cref="Saida.FaturaVencimento"/>, vale a data da
/// saída (compatibilidade, D-10).</item>
/// <item>Saída de categoria de dívida em outra forma de pagamento conta pelo mês de
/// <see cref="Saida.Data"/> (nas séries, a data já é o vencimento).</item>
/// <item>Cada saída conta uma única vez, mesmo sendo dívida paga no Crédito.</item>
/// <item>A situação (Pendente/Paga) não altera o valor, como no saldo (D-12).</item>
/// </list>
/// Serviço puro: não lê relógio nem banco; a posição vem do chamador (C-30).
/// </summary>
public static class ComprometidoCalculator
{
    /// <param name="posicao">Data da posição dos saldos; só o mês e o ano importam.</param>
    /// <param name="saidas">Saídas já geradas, de qualquer ano.</param>
    /// <param name="categoriasDeDivida">Ids das categorias Financiamento e Renegociações.</param>
    public static decimal Calcular(
        DateOnly posicao,
        IEnumerable<Saida> saidas,
        IEnumerable<int> categoriasDeDivida)
    {
        ArgumentNullException.ThrowIfNull(saidas);
        ArgumentNullException.ThrowIfNull(categoriasDeDivida);

        var dividas = categoriasDeDivida.ToHashSet();
        var primeiroMesComprometido = PrimeiroDiaDoMes(posicao).AddMonths(1);

        return saidas
            .Where(s => s.FormaPagamento == FormaPagamento.Credito || dividas.Contains(s.CategoriaId))
            .Where(s => PrimeiroDiaDoMes(MesDoPagamento(s)) >= primeiroMesComprometido)
            .Sum(s => s.Valor);
    }

    private static DateOnly MesDoPagamento(Saida saida) =>
        saida.FormaPagamento == FormaPagamento.Credito
            ? saida.FaturaVencimento ?? saida.Data
            : saida.Data;

    private static DateOnly PrimeiroDiaDoMes(DateOnly data) => new(data.Year, data.Month, 1);
}
