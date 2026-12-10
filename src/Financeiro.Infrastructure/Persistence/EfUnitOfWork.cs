using Financeiro.Application.Repositories;

namespace Financeiro.Infrastructure.Persistence;

/// <summary>
/// D-33: unidade de trabalho com a transação do <see cref="FinanceiroDbContext"/>. Os repositórios do mesmo escopo
/// usam o mesmo contexto, então tudo o que eles gravarem dentro da operação entra na transação.
/// Sem o <c>CommitAsync</c> (exceção no meio), a transação é desfeita ao ser descartada.
/// </summary>
internal sealed class EfUnitOfWork(FinanceiroDbContext context) : IUnitOfWork
{
    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await operation(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
