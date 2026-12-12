using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>Leitura para o <c>SaldoGuard</c> (D-31) e gravação, listagem, edição e exclusão da transferência (T-28, D-40).</summary>
internal sealed class TransferenciaRepository(FinanceiroDbContext context)
    : EfRepository<Transferencia>(context), ITransferenciaRepository
{
    public async Task<IReadOnlyList<Transferencia>> ListAsync(CancellationToken cancellationToken = default) =>
        await Context.Transferencias.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Transferencia>> ListAsync(
        DateOnly? de,
        DateOnly? ate,
        Pessoa? origem,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Transferencias.AsNoTracking();
        if (de is not null)
        {
            query = query.Where(t => t.Data >= de);
        }

        if (ate is not null)
        {
            query = query.Where(t => t.Data <= ate);
        }

        // Origem não é coluna (D-40): a pessoa filtra pela origem, que vem do sentido.
        if (origem is not null)
        {
            var sentido = origem == Pessoa.Ari ? SentidoTransferencia.AriParaAsafe : SentidoTransferencia.AsafeParaAri;
            query = query.Where(t => t.Sentido == sentido);
        }

        return await query.OrderBy(t => t.Data).ThenBy(t => t.Id).ToListAsync(cancellationToken);
    }

    /// <summary>A transferência veio de <see cref="EfRepository{TEntity}.GetByIdAsync"/> e está rastreada pelo contexto.</summary>
    public Task UpdateAsync(Transferencia entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(Transferencia entity, CancellationToken cancellationToken = default)
    {
        Context.Transferencias.Remove(entity);
        await SaveChangesAsync(cancellationToken);
    }
}
