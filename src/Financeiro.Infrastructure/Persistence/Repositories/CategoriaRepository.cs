using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class CategoriaRepository(FinanceiroDbContext context)
    : EfRepository<Categoria>(context), ICategoriaRepository
{
    public async Task<IReadOnlyList<Categoria>> ListAsync(bool somenteAtivas, CancellationToken cancellationToken = default)
    {
        var query = Context.Categorias.AsNoTracking();
        if (somenteAtivas)
        {
            query = query.Where(c => c.Ativa);
        }

        return await query.OrderBy(c => c.Nome).ThenBy(c => c.Id).ToListAsync(cancellationToken);
    }

    /// <summary>A igualdade é feita no banco, pela collation da coluna (D-25).</summary>
    public Task<bool> NameExistsAsync(string nome, int? exceptId, CancellationToken cancellationToken = default) =>
        Context.Categorias.AnyAsync(c => c.Nome == nome && (exceptId == null || c.Id != exceptId), cancellationToken);

    /// <summary>A categoria veio de <see cref="EfRepository{TEntity}.GetByIdAsync"/> e está rastreada pelo contexto.</summary>
    public Task UpdateAsync(Categoria entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);
}
