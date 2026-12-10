using Financeiro.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>
/// Base dos repositórios com EF Core (D-02, D-16): gravar uma entidade nova e ler pela chave.
/// <c>CriadoEm</c> é preenchido pelo <see cref="CriadoEmInterceptor"/> ao gravar (C-30).
/// A violação de índice único vira <see cref="UniqueConstraintException"/> (D-25), e a de chave estrangeira,
/// <see cref="ForeignKeyConstraintException"/> (D-27).
/// </summary>
internal abstract class EfRepository<TEntity>(FinanceiroDbContext context)
    where TEntity : class
{
    private const string KeyPropertyName = "Id";

    protected FinanceiroDbContext Context => context;

    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        context.Set<TEntity>().Add(entity);
        await SaveChangesAsync(cancellationToken);
    }

    public Task<TEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        context.Set<TEntity>().SingleOrDefaultAsync(e => EF.Property<int>(e, KeyPropertyName) == id, cancellationToken);

    protected async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry })
        {
            throw new UniqueConstraintException(exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is MySqlException { ErrorCode: MySqlErrorCode.RowIsReferenced2 or MySqlErrorCode.NoReferencedRow2 })
        {
            throw new ForeignKeyConstraintException(exception);
        }
    }
}
