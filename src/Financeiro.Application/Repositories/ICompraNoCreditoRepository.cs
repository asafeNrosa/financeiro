using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Leitura das compras no crédito que compõem as faturas de um cartão (D-41). A implementação fica na Infraestrutura;
/// esta interface não conhece o EF Core.
/// </summary>
public interface ICompraNoCreditoRepository
{
    /// <summary>
    /// Compras no crédito do cartão com <c>FaturaReferencia</c> entre <paramref name="referenciaDe"/> e
    /// <paramref name="referenciaAte"/> (inclusive), avulsas ou geradas por série, ordenadas por data e por id.
    /// </summary>
    Task<IReadOnlyList<Saida>> ListComprasDoCartaoAsync(
        int cartaoId,
        DateOnly referenciaDe,
        DateOnly referenciaAte,
        CancellationToken cancellationToken = default);
}
