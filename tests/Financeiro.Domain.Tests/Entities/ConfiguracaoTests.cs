using Financeiro.Domain.Entities;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>T-19: regras da entidade <see cref="Configuracao"/> (RF-04, RN-21, D-26).</summary>
public class ConfiguracaoTests
{
    [Fact]
    public void T19_Criar_GuardaAnoESaldosComCentavosNaLinhaUnica()
    {
        var configuracao = Configuracao.Criar(2027, 1234.56m, 0.01m);

        Assert.Equal(Configuracao.IdUnico, configuracao.Id);
        Assert.Equal(2027, configuracao.AnoInicial);
        Assert.Equal(1234.56m, configuracao.SaldoInicialContaAri);
        Assert.Equal(0.01m, configuracao.SaldoInicialContaAsafe);
    }

    [Fact]
    public void T19_Criar_SaldosZero_SaoAceitos()
    {
        var configuracao = Configuracao.Criar(2031, 0m, 0m);

        Assert.Equal(0m, configuracao.SaldoInicialContaAri);
        Assert.Equal(0m, configuracao.SaldoInicialContaAsafe);
    }

    [Theory]
    [InlineData(-0.01, 0, "saldoInicialContaAri")]
    [InlineData(0, -100, "saldoInicialContaAsafe")]
    public void T19_Criar_SaldoNegativo_EhRecusado(decimal ari, decimal asafe, string campo)
    {
        var erro = Assert.Throws<DomainException>(() => Configuracao.Criar(2027, ari, asafe));

        Assert.Equal(campo, erro.Campo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2027)]
    [InlineData(10000)]
    public void T19_Criar_AnoInvalido_EhRecusado(int ano)
    {
        var erro = Assert.Throws<DomainException>(() => Configuracao.Criar(ano, 10m, 10m));

        Assert.Equal("anoInicial", erro.Campo);
    }

    [Fact]
    public void T19_InformarSaldosIniciais_NoAnoInicial_CorrigeOsSaldos()
    {
        var configuracao = Configuracao.Criar(2027, 100m, 200m);

        configuracao.InformarSaldosIniciais(2027, 150.25m, 0m);

        Assert.Equal(2027, configuracao.AnoInicial);
        Assert.Equal(150.25m, configuracao.SaldoInicialContaAri);
        Assert.Equal(0m, configuracao.SaldoInicialContaAsafe);
    }

    [Theory]
    [InlineData(2028)]
    [InlineData(2026)]
    public void RN21_InformarSaldosIniciais_EmAnoDiferenteDoInicial_EhRecusadoEMantemTudo(int outroAno)
    {
        var configuracao = Configuracao.Criar(2027, 100m, 200m);

        Assert.Throws<RegraDeNegocioException>(() => configuracao.InformarSaldosIniciais(outroAno, 999m, 999m));

        Assert.Equal(2027, configuracao.AnoInicial);
        Assert.Equal(100m, configuracao.SaldoInicialContaAri);
        Assert.Equal(200m, configuracao.SaldoInicialContaAsafe);
    }

    [Fact]
    public void T19_InformarSaldosIniciais_SaldoNegativo_EhRecusadoEMantemOsSaldos()
    {
        var configuracao = Configuracao.Criar(2027, 100m, 200m);

        var erro = Assert.Throws<DomainException>(() => configuracao.InformarSaldosIniciais(2027, -1m, 50m));

        Assert.Equal("saldoInicialContaAri", erro.Campo);
        Assert.Equal(100m, configuracao.SaldoInicialContaAri);
        Assert.Equal(200m, configuracao.SaldoInicialContaAsafe);
    }
}
