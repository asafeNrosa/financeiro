namespace Financeiro.Application.Repositories;

/// <summary>
/// Unidade de trabalho (D-33): executa um conjunto de gravações como uma única transação.
/// Se a <c>operation</c> lançar exceção, nada do que ela gravou fica no banco.
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Executa <paramref name="operation"/> numa transação e confirma ao fim; em caso de exceção, desfaz tudo e relança.</summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default);
}
