using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Leitura das saídas que os alertas precisam (D-46), sem trazer as futuras que não podem alertar.
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ISaidaParaAlertaRepository
{
    /// <summary>
    /// As saídas que pesam no saldo até <paramref name="hoje"/> (D-05), as contas de série pendentes com vencimento até
    /// <paramref name="limite"/> e as compras no crédito cuja fatura vence até <paramref name="limite"/> (as duas datas,
    /// inclusive), ordenadas por data e por id. É só um pré-filtro: quem decide o alerta é o <c>AlertaCalculator</c>.
    /// </summary>
    Task<IReadOnlyList<Saida>> ListParaAlertasAsync(
        DateOnly hoje, DateOnly limite, CancellationToken cancellationToken = default);
}
