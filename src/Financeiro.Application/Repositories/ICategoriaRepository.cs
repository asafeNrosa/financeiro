using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>Acesso a <see cref="Categoria"/> usado pelo serviço de categorias (C-07, D-25).</summary>
public interface ICategoriaRepository
{
    /// <summary>Categorias ordenadas por nome; com <paramref name="somenteAtivas"/>, só as ativas (B-05).</summary>
    Task<IReadOnlyList<Categoria>> ListAsync(bool somenteAtivas, CancellationToken cancellationToken = default);

    /// <summary>Devolve a categoria com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Categoria?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Diz se já existe outra categoria (diferente de <paramref name="exceptId"/>) com o mesmo nome,
    /// pela comparação do banco: sem diferenciar maiúsculas nem acentos (D-25).
    /// </summary>
    Task<bool> NameExistsAsync(string nome, int? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Grava uma categoria nova. Lança <see cref="UniqueConstraintException"/> se o nome colidir.</summary>
    Task AddAsync(Categoria entity, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de uma categoria lida por este repositório. Lança <see cref="UniqueConstraintException"/> se o nome colidir.</summary>
    Task UpdateAsync(Categoria entity, CancellationToken cancellationToken = default);
}
