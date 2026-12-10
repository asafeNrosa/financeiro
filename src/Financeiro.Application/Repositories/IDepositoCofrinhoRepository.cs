using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Leitura de <see cref="DepositoCofrinho"/> para o <c>SaldoGuard</c> (D-14, D-31).
/// Criar depósito é da T-27; aqui só há leitura.
/// </summary>
public interface IDepositoCofrinhoRepository
{
    /// <summary>Todos os depósitos em cofrinho, de qualquer data (D-05).</summary>
    Task<IReadOnlyList<DepositoCofrinho>> ListAsync(CancellationToken cancellationToken = default);
}
