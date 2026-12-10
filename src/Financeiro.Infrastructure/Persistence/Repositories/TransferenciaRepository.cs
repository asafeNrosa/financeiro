using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>Só leitura (D-31); gravar transferência é da T-28.</summary>
internal sealed class TransferenciaRepository(FinanceiroDbContext context) : ITransferenciaRepository
{
    public async Task<IReadOnlyList<Transferencia>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.Transferencias.AsNoTracking().ToListAsync(cancellationToken);
}
