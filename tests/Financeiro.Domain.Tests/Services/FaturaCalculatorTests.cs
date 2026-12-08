using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class FaturaCalculatorTests
{
    private static DateOnly D(int ano, int mes, int dia) => new(ano, mes, dia);

    [Fact]
    public void CA15_CompraNoDiaDoFechamento_EntraNaFaturaQueFechaNoMes()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 3, 10), diaFechamento: 10, diaVencimento: 17);

        Assert.Equal(D(2027, 3, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 3, 17), fatura.FaturaVencimento);
    }

    [Fact]
    public void CA16_CompraDepoisDoFechamento_EntraNaFaturaDoMesSeguinte()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 3, 11), diaFechamento: 10, diaVencimento: 17);

        Assert.Equal(D(2027, 4, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 4, 17), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    public void CA17_VencimentoMenorQueFechamento_VenceNoMesSeguinte(int diaDaCompra)
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 3, diaDaCompra), diaFechamento: 25, diaVencimento: 5);

        Assert.Equal(D(2027, 3, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 4, 5), fatura.FaturaVencimento);
    }

    [Fact]
    public void CA17_VencimentoIgualAoFechamento_VenceNoMesSeguinte()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 3, 5), diaFechamento: 10, diaVencimento: 10);

        Assert.Equal(D(2027, 3, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 4, 10), fatura.FaturaVencimento);
    }

    [Fact]
    public void CA18_Vencimento31EmFevereiro2027_VenceNoDia28()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 2, 5), diaFechamento: 10, diaVencimento: 31);

        Assert.Equal(D(2027, 2, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 2, 28), fatura.FaturaVencimento);
    }

    [Fact]
    public void CA18_Vencimento31EmFevereiroBissexto_VenceNoDia29()
    {
        var fatura = FaturaCalculator.Calcular(D(2028, 2, 5), diaFechamento: 10, diaVencimento: 31);

        Assert.Equal(D(2028, 2, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2028, 2, 29), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(2027, 28)]
    [InlineData(2028, 29)]
    public void B11_Fechamento31EmFevereiro_CompraNoUltimoDiaEntraNaFaturaDeFevereiro(int ano, int ultimoDia)
    {
        var fatura = FaturaCalculator.Calcular(D(ano, 2, ultimoDia), diaFechamento: 31, diaVencimento: 10);

        Assert.Equal(D(ano, 2, 1), fatura.FaturaReferencia);
        Assert.Equal(D(ano, 3, 10), fatura.FaturaVencimento);
    }

    [Fact]
    public void B11_Fechamento30EmFevereiroBissexto_Compra29EntraNaFaturaDeFevereiro()
    {
        var fatura = FaturaCalculator.Calcular(D(2028, 2, 29), diaFechamento: 30, diaVencimento: 7);

        Assert.Equal(D(2028, 2, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2028, 3, 7), fatura.FaturaVencimento);
    }

    [Fact]
    public void B11_Fechamento29EmFevereiroNaoBissexto_Compra28EntraNaFaturaDeFevereiro()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 2, 28), diaFechamento: 29, diaVencimento: 5);

        Assert.Equal(D(2027, 2, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 3, 5), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(11)]
    public void B11_Fechamento31EmMesDe30Dias_CompraNoDia30EntraNaFaturaDoMes(int mes)
    {
        var fatura = FaturaCalculator.Calcular(D(2027, mes, 30), diaFechamento: 31, diaVencimento: 8);

        Assert.Equal(D(2027, mes, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, mes + 1, 8), fatura.FaturaVencimento);
    }

    [Fact]
    public void B11_Fechamento31EmMesDe31Dias_CompraNoDia31EntraNaFaturaDoMes()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 5, 31), diaFechamento: 31, diaVencimento: 8);

        Assert.Equal(D(2027, 5, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 6, 8), fatura.FaturaVencimento);
    }

    [Fact]
    public void B11_Vencimento31EmMesDe30Dias_VenceNoDia30()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 4, 2), diaFechamento: 10, diaVencimento: 31);

        Assert.Equal(D(2027, 4, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 4, 30), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(2027)]
    [InlineData(2031)]
    public void RN08_CompraEmDezembroDepoisDoFechamento_EntraNaFaturaDeJaneiroDoAnoSeguinte(int ano)
    {
        var fatura = FaturaCalculator.Calcular(D(ano, 12, 20), diaFechamento: 10, diaVencimento: 17);

        Assert.Equal(D(ano + 1, 1, 1), fatura.FaturaReferencia);
        Assert.Equal(D(ano + 1, 1, 17), fatura.FaturaVencimento);
    }

    [Fact]
    public void RN08_FaturaQueFechaEmDezembro_ComVencimentoMenor_VenceEmJaneiroDoAnoSeguinte()
    {
        var fatura = FaturaCalculator.Calcular(D(2029, 12, 3), diaFechamento: 25, diaVencimento: 5);

        Assert.Equal(D(2029, 12, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2030, 1, 5), fatura.FaturaVencimento);
    }

    [Fact]
    public void RN08_CompraEmDezembroDepoisDoFechamento_ComVencimentoMenor_VenceEmFevereiroDoAnoSeguinte()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 12, 28), diaFechamento: 25, diaVencimento: 5);

        Assert.Equal(D(2028, 1, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2028, 2, 5), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    [InlineData(2035)]
    public void CA15_MesmaRegraEmQualquerAno(int ano)
    {
        var fatura = FaturaCalculator.Calcular(D(ano, 3, 10), diaFechamento: 10, diaVencimento: 17);

        Assert.Equal(D(ano, 3, 1), fatura.FaturaReferencia);
        Assert.Equal(D(ano, 3, 17), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(32, 10)]
    [InlineData(10, 0)]
    [InlineData(10, 32)]
    public void RN08_DiaForaDe1A31_EhRecusado(int diaFechamento, int diaVencimento)
    {
        Assert.Throws<DomainException>(() =>
            FaturaCalculator.Calcular(D(2027, 3, 10), diaFechamento, diaVencimento));
    }

    [Theory]
    [InlineData(2027, 3, 10)]
    [InlineData(2027, 12, 31)]
    [InlineData(2028, 2, 29)]
    [InlineData(2031, 1, 1)]
    public void RN08_D10_CartaoSemOsDoisDias_VencimentoEhADataDaCompra(int ano, int mes, int dia)
    {
        var fatura = FaturaCalculator.Calcular(D(ano, mes, dia), diaFechamento: null, diaVencimento: null);

        Assert.Equal(D(ano, mes, 1), fatura.FaturaReferencia);
        Assert.Equal(D(ano, mes, dia), fatura.FaturaVencimento);
    }

    [Fact]
    public void RN08_D10_CartaoSemDiaDeFechamento_UsaCompatibilidade()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 3, 11), diaFechamento: null, diaVencimento: 17);

        Assert.Equal(D(2027, 3, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 3, 11), fatura.FaturaVencimento);
    }

    [Fact]
    public void RN08_D10_CartaoSemDiaDeVencimento_UsaCompatibilidade()
    {
        var fatura = FaturaCalculator.Calcular(D(2027, 3, 11), diaFechamento: 10, diaVencimento: null);

        Assert.Equal(D(2027, 3, 1), fatura.FaturaReferencia);
        Assert.Equal(D(2027, 3, 11), fatura.FaturaVencimento);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(null, 32)]
    [InlineData(0, null)]
    [InlineData(32, null)]
    public void RN08_D10_DiaNuloComOutroForaDe1A31_EhRecusado(int? diaFechamento, int? diaVencimento)
    {
        Assert.Throws<DomainException>(() =>
            FaturaCalculator.Calcular(D(2027, 3, 10), diaFechamento, diaVencimento));
    }
}
