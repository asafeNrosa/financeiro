using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="Cofrinho"/> usado pelos serviços de aplicação (C-07, D-02, D-27).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ICofrinhoRepository
{
    /// <summary>Cofrinhos ordenados por nome, ativos e desativados (D-27).</summary>
    Task<IReadOnlyList<Cofrinho>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Grava o cofrinho novo. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos. Lança <see cref="UniqueConstraintException"/> se o nome colidir.</summary>
    Task AddAsync(Cofrinho entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve o cofrinho com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Cofrinho?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Diz se já existe outro cofrinho (diferente de <paramref name="exceptId"/>) com o mesmo nome,
    /// pela comparação do banco: sem diferenciar maiúsculas nem acentos (D-27).
    /// </summary>
    Task<bool> NameExistsAsync(string nome, int? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de um cofrinho lido por este repositório. Lança <see cref="UniqueConstraintException"/> se o nome colidir.</summary>
    Task UpdateAsync(Cofrinho entity, CancellationToken cancellationToken = default);

    /// <summary>Exclui um cofrinho lido por este repositório. Lança <see cref="ForeignKeyConstraintException"/> se ele tiver lançamentos.</summary>
    Task DeleteAsync(Cofrinho entity, CancellationToken cancellationToken = default);

    /// <summary>Leitura: depósitos feitos no cofrinho, de qualquer data (RN-06).</summary>
    Task<IReadOnlyList<DepositoCofrinho>> ListDepositosAsync(int cofrinhoId, CancellationToken cancellationToken = default);

    /// <summary>Leitura: saídas ligadas ao cofrinho, de qualquer data (RN-04, RN-06).</summary>
    Task<IReadOnlyList<Saida>> ListSaidasAsync(int cofrinhoId, CancellationToken cancellationToken = default);
}
