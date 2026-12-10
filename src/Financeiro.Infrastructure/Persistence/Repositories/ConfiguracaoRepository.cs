using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class ConfiguracaoRepository(FinanceiroDbContext context)
    : EfRepository<Configuracao>(context), IConfiguracaoRepository
{
    public Task<Configuracao?> GetAsync(CancellationToken cancellationToken = default) =>
        GetByIdAsync(Configuracao.IdUnico, cancellationToken);

    /// <summary>A configuração veio de <see cref="GetAsync"/> e está rastreada pelo contexto.</summary>
    public Task UpdateAsync(Configuracao entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);
}
