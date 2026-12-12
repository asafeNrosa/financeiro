using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class SerieSaidaRepository(FinanceiroDbContext context)
    : EfRepository<SerieSaida>(context), ISerieSaidaRepository, IRecorrenteAtivaRepository
{
    public Task UpdateAsync(SerieSaida entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task<IReadOnlyList<RecorrenteAtiva>> ListRecorrentesAtivasAsync(CancellationToken cancellationToken = default)
    {
        var recorrentes = await Context.SeriesSaida
            .AsNoTracking()
            .Where(s => s.Tipo == TipoSerie.Recorrente && s.Ativa)
            .OrderBy(s => s.Id)
            .Select(s => new
            {
                Serie = s,
                Ultima = Context.Saidas.Where(o => o.SerieId == s.Id).Max(o => (DateOnly?)o.Data),
            })
            .ToListAsync(cancellationToken);

        return recorrentes.Select(r => new RecorrenteAtiva(r.Serie, r.Ultima)).ToList();
    }
}
