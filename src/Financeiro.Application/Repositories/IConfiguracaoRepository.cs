using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>Acesso à linha única de <see cref="Configuracao"/> (C-07, D-26).</summary>
public interface IConfiguracaoRepository
{
    /// <summary>Devolve a configuração, ou <c>null</c> se ainda não foi informada.</summary>
    Task<Configuracao?> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Grava a configuração nova. Lança <see cref="UniqueConstraintException"/> se ela já existir.</summary>
    Task AddAsync(Configuracao entity, CancellationToken cancellationToken = default);

    /// <summary>Grava as mudanças da configuração lida por este repositório.</summary>
    Task UpdateAsync(Configuracao entity, CancellationToken cancellationToken = default);
}
