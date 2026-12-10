using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class CofrinhoRepository(FinanceiroDbContext context) : EfRepository<Cofrinho>(context), ICofrinhoRepository
{
    public async Task<IReadOnlyList<Cofrinho>> ListAsync(CancellationToken cancellationToken = default) =>
        await Context.Cofrinhos.AsNoTracking().OrderBy(c => c.Nome).ThenBy(c => c.Id).ToListAsync(cancellationToken);

    /// <summary>A igualdade é feita no banco, pela collation da coluna (D-27).</summary>
    public Task<bool> NameExistsAsync(string nome, int? exceptId, CancellationToken cancellationToken = default) =>
        Context.Cofrinhos.AnyAsync(c => c.Nome == nome && (exceptId == null || c.Id != exceptId), cancellationToken);

    /// <summary>O cofrinho veio de <see cref="EfRepository{TEntity}.GetByIdAsync"/> e está rastreado pelo contexto.</summary>
    public Task UpdateAsync(Cofrinho entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(Cofrinho entity, CancellationToken cancellationToken = default)
    {
        Context.Cofrinhos.Remove(entity);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DepositoCofrinho>> ListDepositosAsync(int cofrinhoId, CancellationToken cancellationToken = default) =>
        await Context.DepositosCofrinho.AsNoTracking().Where(d => d.CofrinhoId == cofrinhoId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Saida>> ListSaidasAsync(int cofrinhoId, CancellationToken cancellationToken = default) =>
        await Context.Saidas.AsNoTracking().Where(s => s.CofrinhoId == cofrinhoId).ToListAsync(cancellationToken);
}
