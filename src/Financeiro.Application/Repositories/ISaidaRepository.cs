using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="Saida"/> usado pelos serviços de aplicação (C-07, D-02).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ISaidaRepository
{
    /// <summary>Grava a saída nova. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos.</summary>
    Task AddAsync(Saida entity, CancellationToken cancellationToken = default);

    /// <summary>Grava várias saídas novas de uma vez (D-33: as saídas geradas por uma série). Ao voltar, os <c>Id</c> estão preenchidos.</summary>
    Task AddRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default);

    /// <summary>Devolve a saída com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Saida?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saídas com data entre <paramref name="de"/> e <paramref name="ate"/> (inclusive; nulo = sem limite) e, quando
    /// informados, da categoria, da forma e do cartão; ordenadas por data e por id (D-31). Sem nenhum filtro, devolve
    /// todas as saídas, de qualquer ano (D-05).
    /// </summary>
    Task<IReadOnlyList<Saida>> ListAsync(
        DateOnly? de = null,
        DateOnly? ate = null,
        int? categoriaId = null,
        FormaPagamento? forma = null,
        int? cartaoId = null,
        CancellationToken cancellationToken = default);
}
