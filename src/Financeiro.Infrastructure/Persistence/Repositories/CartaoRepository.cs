using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class CartaoRepository(FinanceiroDbContext context) : EfRepository<Cartao>(context), ICartaoRepository
{
    public async Task<IReadOnlyList<Cartao>> ListAsync(CancellationToken cancellationToken = default) =>
        await Context.Cartoes.AsNoTracking().OrderBy(c => c.Nome).ThenBy(c => c.Id).ToListAsync(cancellationToken);

    /// <summary>A igualdade do nome é feita no banco, pela collation da coluna (D-28).</summary>
    public Task<bool> NameExistsAsync(Pessoa pessoa, string nome, int? exceptId, CancellationToken cancellationToken = default) =>
        Context.Cartoes.AnyAsync(
            c => c.Pessoa == pessoa && c.Nome == nome && (exceptId == null || c.Id != exceptId),
            cancellationToken);

    /// <summary>O cartão veio de <see cref="EfRepository{TEntity}.GetByIdAsync"/> e está rastreado pelo contexto.</summary>
    public Task UpdateAsync(Cartao entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task<bool> HasLancamentosAsync(int cartaoId, CancellationToken cancellationToken = default) =>
        await Context.Saidas.AnyAsync(s => s.CartaoId == cartaoId, cancellationToken)
        || await Context.SeriesSaida.AnyAsync(s => s.CartaoId == cartaoId, cancellationToken);
}
