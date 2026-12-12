using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

/// <summary>T-35: quais séries continuam no ano novo e de que mês (RN-18, D-47).</summary>
public class ViradaDeAnoTests
{
    private static SerieSaida Serie(
        DateOnly? fim = null, TipoSerie tipo = TipoSerie.Recorrente, DateOnly? inicio = null) =>
        SerieSaida.Criar(
            tipo, "Internet", 1, 99.90m, FormaPagamento.Pix, Pessoa.Ari, cartaoId: null, diaVencimento: 10,
            inicio ?? new DateOnly(2027, 3, 1), fim, tipo == TipoSerie.Parcelada ? 24 : null);

    [Theory]
    [InlineData(null, true)]
    [InlineData("2027-12-31", false)]
    [InlineData("2028-01-01", true)]
    [InlineData("2028-06-15", true)]
    [InlineData("2030-06-15", true)]
    public void RN18_RecorrenteAtiva_ContinuaSeNaoTerminouAntesDoAnoNovo(string? fim, bool esperado) =>
        Assert.Equal(esperado, ViradaDeAno.Continua(Serie(fim is null ? null : DateOnly.Parse(fim)), 2028));

    [Fact]
    public void RN18_SerieDesativada_NaoContinua()
    {
        var serie = Serie();
        serie.Desativar();

        Assert.False(ViradaDeAno.Continua(serie, 2028));
    }

    [Fact]
    public void RN18_SerieParcelada_NaoEhEstendida() =>
        Assert.False(ViradaDeAno.Continua(Serie(tipo: TipoSerie.Parcelada), 2028));

    /// <summary>D-47: novembro como última ocorrência quer dizer que dezembro foi excluído, e ele não volta.</summary>
    [Theory]
    [InlineData("2027-12-10", 2028)]
    [InlineData("2027-11-10", 2028)]
    [InlineData("2028-12-10", 2029)]
    [InlineData(null, 2028)]
    public void RN18_PrimeiroMes_EhJaneiroDepoisDoUltimoAnoGerado(string? ultima, int anoEsperado) =>
        Assert.Equal(
            new DateOnly(anoEsperado, 1, 1),
            ViradaDeAno.PrimeiroMesAGerar(Serie(), ultima is null ? null : DateOnly.Parse(ultima)));
}
