using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="FaturaPagamento"/> usado pelo serviço de faturas (C-07, D-02, D-11, D-41).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface IFaturaPagamentoRepository
{
    /// <summary>Pagamentos do cartão com mês de referência entre <paramref name="de"/> e <paramref name="ate"/> (inclusive).</summary>
    Task<IReadOnlyList<FaturaPagamento>> ListAsync(int cartaoId, DateOnly de, DateOnly ate, CancellationToken cancellationToken = default);

    /// <summary>Pagamentos de todos os cartões com mês de referência até <paramref name="ate"/> (inclusive), para os alertas (D-46).</summary>
    Task<IReadOnlyList<FaturaPagamento>> ListAteAsync(DateOnly ate, CancellationToken cancellationToken = default);

    /// <summary>O pagamento da fatura do cartão no mês de referência, ou <c>null</c> se ela não foi paga.</summary>
    Task<FaturaPagamento?> GetAsync(int cartaoId, DateOnly mesReferencia, CancellationToken cancellationToken = default);

    /// <summary>Grava o pagamento novo. Lança <see cref="UniqueConstraintException"/> se já houver pagamento do cartão no mês.</summary>
    Task AddAsync(FaturaPagamento entity, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de um pagamento lido por este repositório.</summary>
    Task UpdateAsync(FaturaPagamento entity, CancellationToken cancellationToken = default);
}
