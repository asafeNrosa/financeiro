using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class SaidaRepository(FinanceiroDbContext context) : EfRepository<Saida>(context), ISaidaRepository
{
    public async Task AddRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default)
    {
        Context.Saidas.AddRange(entities);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Saida>> ListAsync(
        DateOnly? de = null,
        DateOnly? ate = null,
        int? categoriaId = null,
        FormaPagamento? forma = null,
        int? cartaoId = null,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Saidas.AsNoTracking();
        if (de is not null)
        {
            query = query.Where(s => s.Data >= de);
        }

        if (ate is not null)
        {
            query = query.Where(s => s.Data <= ate);
        }

        if (categoriaId is not null)
        {
            query = query.Where(s => s.CategoriaId == categoriaId);
        }

        if (forma is not null)
        {
            query = query.Where(s => s.FormaPagamento == forma);
        }

        if (cartaoId is not null)
        {
            query = query.Where(s => s.CartaoId == cartaoId);
        }

        return await query.OrderBy(s => s.Data).ThenBy(s => s.Id).ToListAsync(cancellationToken);
    }
}
