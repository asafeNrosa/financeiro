using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="Entrada"/> usado pelos serviços de aplicação (C-07, D-02, D-30).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface IEntradaRepository
{
    /// <summary>Grava a entrada nova. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos.</summary>
    Task AddAsync(Entrada entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve a entrada com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Entrada?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Entradas com data entre <paramref name="de"/> e <paramref name="ate"/> (inclusive; nulo = sem limite) e da
    /// <paramref name="pessoa"/> (nulo = as duas), ordenadas por data e por id (D-30).
    /// </summary>
    Task<IReadOnlyList<Entrada>> ListAsync(DateOnly? de, DateOnly? ate, Pessoa? pessoa, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de uma entrada lida por este repositório.</summary>
    Task UpdateAsync(Entrada entity, CancellationToken cancellationToken = default);

    /// <summary>Exclui uma entrada lida por este repositório.</summary>
    Task DeleteAsync(Entrada entity, CancellationToken cancellationToken = default);
}
