using Financeiro.Domain.Entities;

namespace Financeiro.Application.Repositories;

/// <summary>Série recorrente ativa e a data da última saída gravada dela; nula se não houver nenhuma (D-47).</summary>
public sealed record RecorrenteAtiva(SerieSaida Serie, DateOnly? UltimaOcorrencia);

/// <summary>
/// Leitura das séries que a virada de ano pode estender (RN-18, D-47). A implementação fica na Infraestrutura;
/// esta interface não conhece o EF Core.
/// </summary>
public interface IRecorrenteAtivaRepository
{
    /// <summary>Séries recorrentes ativas, ordenadas por id.</summary>
    Task<IReadOnlyList<RecorrenteAtiva>> ListRecorrentesAtivasAsync(CancellationToken cancellationToken = default);
}
