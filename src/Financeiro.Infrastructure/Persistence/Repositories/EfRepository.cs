using Financeiro.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Financeiro.Infrastructure.Persistence.Repositories;

/// <summary>
/// Base dos repositórios com EF Core (D-02, D-16): gravar uma entidade nova e ler pela chave.
/// <c>CriadoEm</c> é preenchido pelo <see cref="CriadoEmInterceptor"/> ao gravar (C-30).
/// A violação de índice único vira <see cref="UniqueConstraintException"/> (D-25), e a de chave estrangeira,
/// <see cref="ForeignKeyConstraintException"/> (D-27). Impasse, espera esgotada por trava ou linha que outra transação
/// mudou depois da leitura vira <see cref="ConcurrentWriteException"/> (D-48, D-53).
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
        catch (Exception exception) when (EhDisputaPorTrava(exception))
        {
            throw new ConcurrentWriteException(exception);
        }
    }

    /// <summary>O provedor embrulha esses erros, que considera transitórios, em mais de uma exceção.</summary>
    private static bool EhDisputaPorTrava(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is MySqlException
                {
                    ErrorCode: MySqlErrorCode.LockDeadlock or MySqlErrorCode.LockWaitTimeout or MySqlErrorCode.CheckRead,
                })
            {
                return true;
            }
        }

        return false;
    }
}
