using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Repositories;

/// <summary>
/// Acesso a <see cref="Cartao"/> usado pelos serviços de aplicação (C-07, D-02, D-28).
/// A implementação fica na Infraestrutura; esta interface não conhece o EF Core.
/// </summary>
public interface ICartaoRepository
{
    /// <summary>Cartões ordenados por nome (e por id no empate), ativos e desativados (D-28).</summary>
    Task<IReadOnlyList<Cartao>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Grava o cartão novo. Ao voltar, o <c>Id</c> e o <c>CriadoEm</c> estão preenchidos. Lança <see cref="UniqueConstraintException"/> se o nome colidir.</summary>
    Task AddAsync(Cartao entity, CancellationToken cancellationToken = default);

    /// <summary>Devolve o cartão com o <paramref name="id"/> informado, ou <c>null</c> se não existir.</summary>
    Task<Cartao?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Diz se a <paramref name="pessoa"/> já tem outro cartão (diferente de <paramref name="exceptId"/>) com o mesmo nome,
    /// pela comparação do banco: sem diferenciar maiúsculas nem acentos (D-28).
    /// </summary>
    Task<bool> NameExistsAsync(Pessoa pessoa, string nome, int? exceptId, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças de um cartão lido por este repositório. Lança <see cref="UniqueConstraintException"/> se o nome colidir.</summary>
    Task UpdateAsync(Cartao entity, CancellationToken cancellationToken = default);

    /// <summary>Diz se há alguma saída ou série de saída ligada ao cartão (D-28).</summary>
    Task<bool> HasLancamentosAsync(int cartaoId, CancellationToken cancellationToken = default);
}
