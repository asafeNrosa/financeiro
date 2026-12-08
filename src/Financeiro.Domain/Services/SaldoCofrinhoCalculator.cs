using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>Saldo de um cofrinho em uma data e o percentual da meta atingido.</summary>
/// <param name="Saldo">RN-06: saldo inicial + depósitos − saídas pagas com o cofrinho.</param>
/// <param name="PercentualMeta">RN-07: saldo ÷ meta, em fração (1 = 100%). Meta 0 → 0.</param>
public sealed record SaldoCofrinho(decimal Saldo, decimal PercentualMeta);

/// <summary>
/// RN-06 e RN-07: calcula o saldo do cofrinho até uma data (inclusive), somando movimentos
/// de qualquer ano (D-05), e o percentual da meta. O saldo nunca é gravado (C-09).
/// Só entram depósitos do próprio cofrinho e saídas com forma Cofrinho e o mesmo CofrinhoId.
/// </summary>
public static class SaldoCofrinhoCalculator
{
    public static SaldoCofrinho Calcular(
        Cofrinho cofrinho,
        IEnumerable<DepositoCofrinho> depositos,
        IEnumerable<Saida> saidas,
        DateOnly dataLimite)
    {
        ArgumentNullException.ThrowIfNull(cofrinho);
        ArgumentNullException.ThrowIfNull(depositos);
        ArgumentNullException.ThrowIfNull(saidas);

        var totalDepositos = depositos
            .Where(d => d.CofrinhoId == cofrinho.Id && d.Data <= dataLimite)
            .Sum(d => d.Valor);

        var totalSaidas = saidas
            .Where(s => s.FormaPagamento == FormaPagamento.Cofrinho
                && s.CofrinhoId == cofrinho.Id
                && s.Data <= dataLimite)
            .Sum(s => s.Valor);

        var saldo = cofrinho.SaldoInicial + totalDepositos - totalSaidas;
        var percentual = cofrinho.Meta == 0m ? 0m : saldo / cofrinho.Meta;

        return new SaldoCofrinho(saldo, percentual);
    }
}
