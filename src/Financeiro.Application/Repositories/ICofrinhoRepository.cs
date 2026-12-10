using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="Cofrinho"/> usado pelos serviços de aplicação (C-07, D-02).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ICofrinhoRepository
{
    /// <summary>Grava o cofrinho nova. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos.</summary>
    Task AddAsync(Cofrinho entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve o cofrinho com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Cofrinho?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
}
