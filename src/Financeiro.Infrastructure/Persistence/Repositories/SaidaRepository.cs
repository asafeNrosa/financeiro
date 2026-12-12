using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class SaidaRepository(FinanceiroDbContext context)
    : EfRepository<Saida>(context), ISaidaRepository, ICompraNoCreditoRepository, ISaidaParaAlertaRepository
{
    public async Task AddRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default)
    {
        Context.Saidas.AddRange(entities);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Saida>> ListDaSerieAsync(
        int serieId, DateOnly aPartirDe, CancellationToken cancellationToken = default) =>
        await Context.Saidas
            .Where(s => s.SerieId == serieId && s.Data >= aPartirDe)
            .OrderBy(s => s.Data)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Saida>> ListComprasDoCartaoAsync(
        int cartaoId, DateOnly referenciaDe, DateOnly referenciaAte, CancellationToken cancellationToken = default) =>
        await Context.Saidas
            .AsNoTracking()
            .Where(s => s.FormaPagamento == FormaPagamento.Credito
                && s.CartaoId == cartaoId
                && s.FaturaReferencia >= referenciaDe
                && s.FaturaReferencia <= referenciaAte)
            .OrderBy(s => s.Data)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Saida>> ListParaAlertasAsync(
        DateOnly hoje, DateOnly limite, CancellationToken cancellationToken = default) =>
        await Context.Saidas
            .AsNoTracking()
            .Where(s => s.FormaPagamento == FormaPagamento.Credito
                ? (s.FaturaVencimento ?? s.Data) <= limite
                : s.Data <= hoje
                    || (s.SerieId != null && s.Situacao == SituacaoConta.Pendente && s.Vencimento <= limite))
            .OrderBy(s => s.Data)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

    public Task UpdateAsync(Saida entity, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public Task UpdateRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default) =>
        SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(Saida entity, CancellationToken cancellationToken = default)
    {
        Context.Saidas.Remove(entity);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default)
    {
        Context.Saidas.RemoveRange(entities);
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
