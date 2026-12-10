using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class SerieSaidaRepository(FinanceiroDbContext context) : EfRepository<SerieSaida>(context), ISerieSaidaRepository
{
    public Task UpdateAsync(SerieSaida entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);
}
