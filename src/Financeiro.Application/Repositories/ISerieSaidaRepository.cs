using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="SerieSaida"/> usado pelos serviços de aplicação (C-07, D-02, D-33).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ISerieSaidaRepository
{
    /// <summary>Grava a série nova. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos.</summary>
    Task AddAsync(SerieSaida entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve a série com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<SerieSaida?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de uma série lida por este repositório (D-35: editar ou desativar).</summary>
    Task UpdateAsync(SerieSaida entity, CancellationToken cancellationToken = default);
}
