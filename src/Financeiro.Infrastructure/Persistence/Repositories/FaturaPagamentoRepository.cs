using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>Pagamentos de fatura (D-11, D-41): leitura por cartão e mês, gravação e correção da data.</summary>
internal sealed class FaturaPagamentoRepository(FinanceiroDbContext context)
    : EfRepository<FaturaPagamento>(context), IFaturaPagamentoRepository
{
    public async Task<IReadOnlyList<FaturaPagamento>> ListAsync(
        int cartaoId, DateOnly de, DateOnly ate, CancellationToken cancellationToken = default) =>
        await Context.FaturaPagamentos
            .AsNoTracking()
            .Where(p => p.CartaoId == cartaoId && p.MesReferencia >= de && p.MesReferencia <= ate)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FaturaPagamento>> ListAteAsync(
        DateOnly ate, CancellationToken cancellationToken = default) =>
        await Context.FaturaPagamentos
            .AsNoTracking()
            .Where(p => p.MesReferencia <= ate)
            .ToListAsync(cancellationToken);

    public Task<FaturaPagamento?> GetAsync(int cartaoId, DateOnly mesReferencia, CancellationToken cancellationToken = default) =>
        Context.FaturaPagamentos.SingleOrDefaultAsync(
            p => p.CartaoId == cartaoId && p.MesReferencia == mesReferencia, cancellationToken);

    /// <summary>O pagamento veio de <see cref="GetAsync"/> e está rastreado pelo contexto.</summary>
    public Task UpdateAsync(FaturaPagamento entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);
}
