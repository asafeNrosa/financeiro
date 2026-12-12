using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>
/// RN-18(b) e D-47: quais séries continuam no ano novo e a partir de que mês. As saídas são geradas pelo
/// <see cref="GeradorDeSeries"/>. Os saldos não passam por aqui: são calculados desde o início (D-05).
/// Serviço puro: não lê relógio nem banco (C-30).
/// </summary>
public static class ViradaDeAno
{
    /// <summary>
    /// A recorrente ativa continua se não tem data final ou se ela é de janeiro do <paramref name="ano"/> em diante.
    /// A parcelada nunca é estendida: as parcelas já existem (RN-18c, B-02).
    /// </summary>
    public static bool Continua(SerieSaida serie, int ano)
    {
        ArgumentNullException.ThrowIfNull(serie);

        return serie.Ativa
            && serie.Tipo == TipoSerie.Recorrente
            && (serie.DataFim is null || serie.DataFim.Value.Year >= ano);
    }

    /// <summary>
    /// O mês seguinte ao último já gerado. Toda geração vai até dezembro (ou até a data final), então o ano da última
    /// ocorrência gravada está completo: o mês excluído com "só esta" não volta (D-35), e repetir a virada não gera nada.
    /// Sem ocorrências gravadas, vale o ano de início da série, gerado na criação (D-33).
    /// </summary>
    public static DateOnly PrimeiroMesAGerar(SerieSaida serie, DateOnly? ultimaOcorrencia)
    {
        ArgumentNullException.ThrowIfNull(serie);

        var ultimoAnoGerado = Math.Max(serie.DataInicio.Year, ultimaOcorrencia?.Year ?? serie.DataInicio.Year);
        return new DateOnly(ultimoAnoGerado, 12, 1).AddMonths(1);
    }
}
