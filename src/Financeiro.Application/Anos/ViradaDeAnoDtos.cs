using Financeiro.Domain.Entities;

namespace Financeiro.Application.Anos;

/// <summary>Resumo do <c>POST /anos/{ano}/virar</c> (RF-20, D-47).</summary>
/// <param name="Ano">O ano novo.</param>
/// <param name="TotalDeSaidas">Quantas saídas foram criadas, somando todas as séries.</param>
/// <param name="Series">As séries que ganharam saídas, por id.</param>
public sealed record ViradaDeAnoResponse(int Ano, int TotalDeSaidas, IReadOnlyList<SerieEstendidaResponse> Series);

/// <summary>O que a virada criou para uma série recorrente (D-47).</summary>
public sealed record SerieEstendidaResponse(
    int SerieId, string Descricao, int SaidasCriadas, DateOnly PrimeiraData, DateOnly UltimaData)
{
    /// <param name="serie">A série estendida.</param>
    /// <param name="saidas">As saídas criadas, em ordem de data; pelo menos uma.</param>
    public static SerieEstendidaResponse De(SerieSaida serie, IReadOnlyList<Saida> saidas) =>
        new(serie.Id, serie.Descricao, saidas.Count, saidas[0].Data, saidas[^1].Data);
}
