using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class GeradorDeSeriesTests
{
    private const int SerieId = 42;
    private const int CategoriaId = 7;
    private const int CartaoId = 3;

    private static DateOnly D(int ano, int mes, int dia) => new(ano, mes, dia);

    private static SerieSaida Parcelada(
        decimal valor, int parcelas, DateOnly inicio, int diaVencimento = 10, string descricao = "Compra") =>
        ComId(SerieSaida.Criar(
            TipoSerie.Parcelada, descricao, CategoriaId, valor, FormaPagamento.Credito,
            Pessoa.Asafe, CartaoId, diaVencimento, inicio, totalParcelas: parcelas));

    private static SerieSaida Recorrente(
        decimal valor, DateOnly inicio, DateOnly? fim = null, int diaVencimento = 10) =>
        ComId(SerieSaida.Criar(
            TipoSerie.Recorrente, "Internet", CategoriaId, valor, FormaPagamento.BoletoDebitoAuto,
            Pessoa.Ari, null, diaVencimento, inicio, dataFim: fim));

    // A série ainda não tem Id antes de ser gravada; o teste simula uma série já salva.
    private static SerieSaida ComId(SerieSaida serie)
    {
        typeof(SerieSaida).GetProperty(nameof(SerieSaida.Id))!.SetValue(serie, SerieId);
        return serie;
    }

    private static SerieSaida Inativa(SerieSaida serie)
    {
        typeof(SerieSaida).GetProperty(nameof(SerieSaida.Ativa))!.SetValue(serie, false);
        return serie;
    }

    private static List<(int Ano, int Mes)> Meses(IEnumerable<Saida> saidas) =>
        saidas.Select(s => (s.Data.Year, s.Data.Month)).ToList();

    private static List<(int, int)> MesesEsperados(int ano, int mesInicial, int quantidade) =>
        Enumerable.Range(0, quantidade)
            .Select(i => new DateOnly(ano, mesInicial, 1).AddMonths(i))
            .Select(d => (d.Year, d.Month))
            .ToList();

    // ---------- Critérios de aceite ----------

    [Fact]
    public void CA05_MecanicaCarroEm5Parcelas_GeraJaneiroAMaioENadaEmJunho()
    {
        var serie = Parcelada(612.50m, 5, D(2027, 1, 15), descricao: "Mecânica carro");

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(5, saidas.Count);
        Assert.All(saidas, s => Assert.Equal(612.50m, s.Valor));
        Assert.All(saidas, s => Assert.Equal("Mecânica carro", s.Descricao));
        Assert.Equal(MesesEsperados(2027, 1, 5), Meses(saidas));
        Assert.Equal([1, 2, 3, 4, 5], saidas.Select(s => s.NumeroParcela!.Value));
        Assert.DoesNotContain(saidas, s => s.Data.Month == 6);
    }

    [Fact]
    public void CA27_12ParcelasAPartirDeOutubro2027_VaoDeOutubro2027ASetembro2028()
    {
        var serie = Parcelada(300.00m, 12, D(2027, 10, 5));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(12, saidas.Count);
        Assert.All(saidas, s => Assert.Equal(300.00m, s.Valor));
        Assert.Equal(MesesEsperados(2027, 10, 12), Meses(saidas));
        Assert.Equal(3, saidas.Count(s => s.Data.Year == 2027));
        Assert.Equal(9, saidas.Count(s => s.Data.Year == 2028));
        Assert.Equal(Enumerable.Range(1, 12), saidas.Select(s => s.NumeroParcela!.Value));
    }

    // ---------- RF-07: recorrente ----------

    [Fact]
    public void RF07_RecorrenteSemFim_GeraAteDezembroDoAnoPedido()
    {
        var serie = Recorrente(120m, D(2027, 1, 10));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(12, saidas.Count);
        Assert.Equal(MesesEsperados(2027, 1, 12), Meses(saidas));
        Assert.All(saidas, s => Assert.Equal(120m, s.Valor));
        Assert.All(saidas, s => Assert.Null(s.NumeroParcela));
    }

    [Fact]
    public void RF07_RecorrenteComDataFimNoMeioDoAno_ParaNoMesDaDataFim()
    {
        var serie = Recorrente(120m, D(2027, 1, 10), fim: D(2027, 6, 1));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(MesesEsperados(2027, 1, 6), Meses(saidas));
    }

    [Fact]
    public void D08_RecorrenteComDataFimEm2029EAteAno2027_GeraSoAteDezembroDe2027()
    {
        var serie = Recorrente(120m, D(2027, 1, 10), fim: D(2029, 8, 1));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(MesesEsperados(2027, 1, 12), Meses(saidas));
    }

    [Fact]
    public void D08_RecorrenteComDataFimEmJunhoEAteAno2027_GeraSoAteJunho()
    {
        var serie = Recorrente(120m, D(2027, 1, 10), fim: D(2027, 6, 30));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(MesesEsperados(2027, 1, 6), Meses(saidas));
    }

    [Fact]
    public void D08_APartirDeJaneiro2028ComDataFimEmMarco2028_GeraJaneiroAMarco()
    {
        var serie = Recorrente(120m, D(2027, 1, 10), fim: D(2028, 3, 15));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2028, aPartirDe: D(2028, 1, 1));

        Assert.Equal(MesesEsperados(2028, 1, 3), Meses(saidas));
    }

    [Fact]
    public void D08_APartirDeJaneiro2028ComDataFimEm2027_NaoGeraNada()
    {
        var serie = Recorrente(120m, D(2027, 1, 10), fim: D(2027, 9, 1));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2028, aPartirDe: D(2028, 1, 1));

        Assert.Empty(saidas);
    }

    [Fact]
    public void RF07_RecorrenteComecandoNoMeioDoAno_GeraDoMesDeInicioADezembro()
    {
        var serie = Recorrente(120m, D(2027, 8, 20), diaVencimento: 20);

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(MesesEsperados(2027, 8, 5), Meses(saidas));
    }

    [Fact]
    public void RF07_APartirDe_NaoRepeteMesesJaGerados()
    {
        var serie = Recorrente(120m, D(2027, 3, 10));
        var anoAtual = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        var anoNovo = GeradorDeSeries.Gerar(serie, ateAno: 2028, aPartirDe: D(2028, 1, 1));

        Assert.Equal(MesesEsperados(2028, 1, 12), Meses(anoNovo));
        Assert.Empty(Meses(anoAtual).Intersect(Meses(anoNovo)));
    }

    [Fact]
    public void RF07_APartirDeAntesDoInicio_ComecaNoMesDeInicio()
    {
        var serie = Recorrente(120m, D(2027, 5, 10));

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027, aPartirDe: D(2027, 1, 1));

        Assert.Equal(MesesEsperados(2027, 5, 8), Meses(saidas));
    }

    // ---------- Campos copiados da série ----------

    [Fact]
    public void RF08_SaidaGerada_FicaPendenteComDadosDaSerie()
    {
        var serie = Parcelada(612.50m, 2, D(2027, 1, 15), diaVencimento: 15, descricao: "Mecânica carro");

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.All(saidas, s =>
        {
            Assert.Equal(SituacaoConta.Pendente, s.Situacao);
            Assert.Equal(SerieId, s.SerieId);
            Assert.Equal(CategoriaId, s.CategoriaId);
            Assert.Equal("Mecânica carro", s.Descricao);
            Assert.Equal(FormaPagamento.Credito, s.FormaPagamento);
            Assert.Equal(Pessoa.Asafe, s.Pessoa);
            Assert.Equal(CartaoId, s.CartaoId);
            Assert.Equal(s.Data, s.Vencimento);
            Assert.Equal(15, s.Data.Day);
            Assert.Null(s.FaturaReferencia);
            Assert.Null(s.FaturaVencimento);
        });
    }

    // ---------- B-11: dia de vencimento maior que o mês ----------

    [Fact]
    public void B11_DiaDeVencimento31_UsaUltimoDiaDeFevereiroEAbril()
    {
        var serie = Recorrente(120m, D(2027, 1, 31), diaVencimento: 31);

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2027);

        Assert.Equal(D(2027, 1, 31), saidas[0].Vencimento);
        Assert.Equal(D(2027, 2, 28), saidas[1].Vencimento);
        Assert.Equal(D(2027, 2, 28), saidas[1].Data);
        Assert.Equal(D(2027, 3, 31), saidas[2].Vencimento);
        Assert.Equal(D(2027, 4, 30), saidas[3].Vencimento);
    }

    [Fact]
    public void B11_DiaDeVencimento31_EmAnoBissextoUsa29DeFevereiro()
    {
        var serie = Parcelada(100m, 2, D(2028, 1, 31), diaVencimento: 31);

        var saidas = GeradorDeSeries.Gerar(serie, ateAno: 2028);

        Assert.Equal(D(2028, 2, 29), saidas[1].Vencimento);
    }

    // ---------- Série inativa ----------

    [Theory]
    [InlineData(TipoSerie.Recorrente)]
    [InlineData(TipoSerie.Parcelada)]
    public void SerieInativa_NaoGeraNada(TipoSerie tipo)
    {
        var serie = tipo == TipoSerie.Parcelada
            ? Parcelada(100m, 5, D(2027, 1, 10))
            : Recorrente(100m, D(2027, 1, 10));

        var saidas = GeradorDeSeries.Gerar(Inativa(serie), ateAno: 2027);

        Assert.Empty(saidas);
    }

    // ---------- C-28: mesma regra em qualquer ano ----------

    [Theory]
    [InlineData(2027)]
    [InlineData(2035)]
    public void C28_MesmaRegraEmQualquerAno(int ano)
    {
        var recorrente = Recorrente(120m, D(ano, 1, 10));
        var parcelada = Parcelada(300m, 12, D(ano, 10, 5));

        var mensais = GeradorDeSeries.Gerar(recorrente, ateAno: ano);
        var parcelas = GeradorDeSeries.Gerar(parcelada, ateAno: ano);

        Assert.Equal(MesesEsperados(ano, 1, 12), Meses(mensais));
        Assert.Equal(MesesEsperados(ano, 10, 12), Meses(parcelas));
        Assert.Equal((ano + 1, 9), Meses(parcelas)[^1]);
    }
}
