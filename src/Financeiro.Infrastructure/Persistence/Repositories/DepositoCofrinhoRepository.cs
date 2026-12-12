using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>Leitura para o <c>SaldoGuard</c> (D-31) e gravação, listagem, edição e exclusão do depósito (T-27, D-38, D-39).</summary>
internal sealed class DepositoCofrinhoRepository(FinanceiroDbContext context)
    : EfRepository<DepositoCofrinho>(context), IDepositoCofrinhoRepository
{
    public async Task<IReadOnlyList<DepositoCofrinho>> ListAsync(CancellationToken cancellationToken = default) =>
        await Context.DepositosCofrinho.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DepositoCofrinho>> ListAsync(
        DateOnly? de,
        DateOnly? ate,
        Pessoa? contaOrigem,
        int? cofrinhoId,
        CancellationToken cancellationToken = default)
    {
        var query = Context.DepositosCofrinho.AsNoTracking();
        if (de is not null)
        {
            query = query.Where(d => d.Data >= de);
        }

        if (ate is not null)
        {
            query = query.Where(d => d.Data <= ate);
        }

        if (contaOrigem is not null)
        {
            query = query.Where(d => d.ContaOrigem == contaOrigem);
        }

        if (cofrinhoId is not null)
        {
            query = query.Where(d => d.CofrinhoId == cofrinhoId);
        }

        return await query.OrderBy(d => d.Data).ThenBy(d => d.Id).ToListAsync(cancellationToken);
    }

    /// <summary>O depósito veio de <see cref="EfRepository{TEntity}.GetByIdAsync"/> e está rastreado pelo contexto.</summary>
    public Task UpdateAsync(DepositoCofrinho entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(DepositoCofrinho entity, CancellationToken cancellationToken = default)
    {
        Context.DepositosCofrinho.Remove(entity);
        await SaveChangesAsync(cancellationToken);
    }
}
