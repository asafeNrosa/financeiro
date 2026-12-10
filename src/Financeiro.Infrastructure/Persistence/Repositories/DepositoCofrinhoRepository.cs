using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>Só leitura (D-31); gravar depósito é da T-27.</summary>
internal sealed class DepositoCofrinhoRepository(FinanceiroDbContext context) : IDepositoCofrinhoRepository
{
    public async Task<IReadOnlyList<DepositoCofrinho>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.DepositosCofrinho.AsNoTracking().ToListAsync(cancellationToken);
}
