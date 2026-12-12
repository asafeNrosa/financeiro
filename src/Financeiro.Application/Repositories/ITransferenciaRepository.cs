using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="Transferencia"/>: leitura para o <c>SaldoGuard</c> (D-14, D-31) e gravação, listagem,
/// edição e exclusão da transferência (T-28, D-40). A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ITransferenciaRepository
{
    /// <summary>Todas as transferências, de qualquer data (D-05).</summary>
    Task<IReadOnlyList<Transferencia>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Transferências com data entre <paramref name="de"/> e <paramref name="ate"/> (inclusive; nulo = sem limite) e com a
    /// <paramref name="origem"/> informada (quem envia; nulo = as duas), ordenadas por data e por id (D-40).
    /// </summary>
    Task<IReadOnlyList<Transferencia>> ListAsync(
        DateOnly? de,
        DateOnly? ate,
        Pessoa? origem,
        CancellationToken cancellationToken = default);

    /// <summary>Grava a transferência nova. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos.</summary>
    Task AddAsync(Transferencia entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve a transferência com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Transferencia?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de uma transferência lida por este repositório.</summary>
    Task UpdateAsync(Transferencia entity, CancellationToken cancellationToken = default);

    /// <summary>Exclui uma transferência lida por este repositório.</summary>
    Task DeleteAsync(Transferencia entity, CancellationToken cancellationToken = default);
}
