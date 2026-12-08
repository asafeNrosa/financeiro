using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class SaldoCofrinhoCalculatorTests
{
    // Cofrinho.Criar não define Id, então o cofrinho dos testes tem Id 0.
    private const int CofrinhoId = 0;
    private const int OutroCofrinhoId = 99;

    private static readonly DateOnly DataLimite = new(2027, 6, 30);

    private static Cofrinho NovoCofrinho(decimal saldoInicial, decimal meta) =>
        Cofrinho.Criar("Ari - Viagem", TitularCofrinho.Ari, "Viagem", saldoInicial, meta);

    private static DepositoCofrinho Deposito(DateOnly data, decimal valor, int cofrinhoId = CofrinhoId) =>
        DepositoCofrinho.Criar(data, valor, cofrinhoId, Pessoa.Ari);

    private static Saida SaidaComCofrinho(DateOnly data, decimal valor, int? cofrinhoId = CofrinhoId) =>
        Saida.Criar(data, 1, "Passagem", valor, FormaPagamento.Cofrinho, Pessoa.Ari, cofrinhoId: cofrinhoId);

    [Fact]
    public void RN06_SoComSaldoInicial_SaldoEhOSaldoInicial()
    {
        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), [], [], DataLimite);

        Assert.Equal(500m, resultado.Saldo);
        Assert.Equal(0.5m, resultado.PercentualMeta);
    }

    [Fact]
    public void RN06_ComDepositos_SomaAoSaldoInicial()
    {
        var depositos = new[]
        {
            Deposito(new DateOnly(2027, 1, 10), 100.25m),
            Deposito(new DateOnly(2027, 3, 5), 49.75m),
        };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), depositos, [], DataLimite);

        Assert.Equal(650m, resultado.Saldo);
    }

    [Fact]
    public void RN06_ComSaidas_SubtraiDoSaldo()
    {
        var depositos = new[] { Deposito(new DateOnly(2027, 2, 1), 300m) };
        var saidas = new[]
        {
            SaidaComCofrinho(new DateOnly(2027, 4, 10), 120.10m),
            SaidaComCofrinho(new DateOnly(2027, 5, 20), 79.90m),
        };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), depositos, saidas, DataLimite);

        Assert.Equal(600m, resultado.Saldo);
        Assert.Equal(0.6m, resultado.PercentualMeta);
    }

    [Fact]
    public void RN06_MovimentosDepoisDaDataLimite_SaoIgnorados()
    {
        var depositos = new[]
        {
            Deposito(DataLimite, 100m),
            Deposito(DataLimite.AddDays(1), 1000m),
        };
        var saidas = new[]
        {
            SaidaComCofrinho(DataLimite, 50m),
            SaidaComCofrinho(DataLimite.AddDays(1), 400m),
        };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), depositos, saidas, DataLimite);

        Assert.Equal(550m, resultado.Saldo);
    }

    [Fact]
    public void RN06_MovimentosDeAnosAnteriores_EntramNoSaldo()
    {
        var depositos = new[] { Deposito(new DateOnly(2026, 11, 15), 200m) };
        var saidas = new[] { SaidaComCofrinho(new DateOnly(2025, 12, 31), 50m) };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), depositos, saidas, DataLimite);

        Assert.Equal(650m, resultado.Saldo);
    }

    [Fact]
    public void RN06_MovimentosDeOutroCofrinhoOuOutraForma_SaoIgnorados()
    {
        var depositos = new[] { Deposito(new DateOnly(2027, 1, 10), 300m, OutroCofrinhoId) };
        var saidas = new[]
        {
            SaidaComCofrinho(new DateOnly(2027, 1, 10), 100m, OutroCofrinhoId),
            Saida.Criar(new DateOnly(2027, 1, 10), 1, "Mercado", 80m, FormaPagamento.Pix, Pessoa.Ari, cofrinhoId: CofrinhoId),
        };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), depositos, saidas, DataLimite);

        Assert.Equal(500m, resultado.Saldo);
    }

    [Fact]
    public void RN07_MetaZero_PercentualEhZero()
    {
        var depositos = new[] { Deposito(new DateOnly(2027, 1, 10), 300m) };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 0m), depositos, [], DataLimite);

        Assert.Equal(800m, resultado.Saldo);
        Assert.Equal(0m, resultado.PercentualMeta);
    }

    [Fact]
    public void RN07_SaldoMaiorQueAMeta_PercentualPassaDe100()
    {
        var depositos = new[] { Deposito(new DateOnly(2027, 1, 10), 1000m) };

        var resultado = SaldoCofrinhoCalculator.Calcular(NovoCofrinho(500m, 1000m), depositos, [], DataLimite);

        Assert.Equal(1500m, resultado.Saldo);
        Assert.Equal(1.5m, resultado.PercentualMeta);
    }
}
