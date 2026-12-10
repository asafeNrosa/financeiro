using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Leitura de <see cref="Transferencia"/> para o <c>SaldoGuard</c> (D-14, D-31).
/// Criar transferência é da T-28; aqui só há leitura.
/// </summary>
public interface ITransferenciaRepository
{
    /// <summary>Todas as transferências, de qualquer data (D-05).</summary>
    Task<IReadOnlyList<Transferencia>> ListAsync(CancellationToken cancellationToken = default);
}
