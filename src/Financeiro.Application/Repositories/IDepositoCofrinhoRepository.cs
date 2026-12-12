using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="DepositoCofrinho"/>: leitura para o <c>SaldoGuard</c> (D-14, D-31) e gravação, listagem,
/// edição e exclusão do depósito (T-27, D-38, D-39). A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface IDepositoCofrinhoRepository
{
    /// <summary>Todos os depósitos em cofrinho, de qualquer data (D-05).</summary>
    Task<IReadOnlyList<DepositoCofrinho>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Depósitos com data entre <paramref name="de"/> e <paramref name="ate"/> (inclusive; nulo = sem limite), da
    /// <paramref name="contaOrigem"/> e do <paramref name="cofrinhoId"/> (nulo = todos), ordenados por data e por id (D-38).
    /// </summary>
    Task<IReadOnlyList<DepositoCofrinho>> ListAsync(
        DateOnly? de,
        DateOnly? ate,
        Pessoa? contaOrigem,
        int? cofrinhoId,
        CancellationToken cancellationToken = default);

    /// <summary>Grava o depósito novo. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos.</summary>
    Task AddAsync(DepositoCofrinho entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve o depósito com o <paramref name="id"/> informado, ou <c>null</c> se não existir (D-39).</summary>
    Task<DepositoCofrinho?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de um depósito lido por este repositório (D-39).</summary>
    Task UpdateAsync(DepositoCofrinho entity, CancellationToken cancellationToken = default);

    /// <summary>Exclui um depósito lido por este repositório (D-39).</summary>
    Task DeleteAsync(DepositoCofrinho entity, CancellationToken cancellationToken = default);
}
