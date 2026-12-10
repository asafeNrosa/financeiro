using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class EntradaRepository(FinanceiroDbContext context) : EfRepository<Entrada>(context), IEntradaRepository
{
    public async Task<IReadOnlyList<Entrada>> ListAsync(
        DateOnly? de, DateOnly? ate, Pessoa? pessoa, CancellationToken cancellationToken = default)
    {
        var query = Context.Entradas.AsNoTracking();
        if (de is not null)
        {
            query = query.Where(e => e.Data >= de);
        }

        if (ate is not null)
        {
            query = query.Where(e => e.Data <= ate);
        }

        if (pessoa is not null)
        {
            query = query.Where(e => e.Pessoa == pessoa);
        }

        return await query.OrderBy(e => e.Data).ThenBy(e => e.Id).ToListAsync(cancellationToken);
    }

    /// <summary>A entrada veio de <see cref="EfRepository{TEntity}.GetByIdAsync"/> e está rastreada pelo contexto.</summary>
    public Task UpdateAsync(Entrada entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(Entrada entity, CancellationToken cancellationToken = default)
    {
        Context.Entradas.Remove(entity);
        await SaveChangesAsync(cancellationToken);
    }
}
