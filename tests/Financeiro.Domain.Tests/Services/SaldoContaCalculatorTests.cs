using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class SaldoContaCalculatorTests
{
    private static readonly DateOnly DataLimite = new(2027, 6, 30);
    private static readonly DateOnly DentroDoLimite = new(2027, 3, 10);
    private static readonly DateOnly DepoisDoLimite = new(2027, 7, 1);

    private static decimal Saldo(
        Pessoa pessoa,
        decimal saldoInicial,
        IEnumerable<Entrada>? entradas = null,
        IEnumerable<Saida>? saidas = null,
        IEnumerable<DepositoCofrinho>? depositos = null,
        IEnumerable<Transferencia>? transferencias = null,
        DateOnly? dataLimite = null) =>
        SaldoContaCalculator.Calcular(
            pessoa,
            saldoInicial,
            dataLimite ?? DataLimite,
            entradas ?? [],
            saidas ?? [],
            depositos ?? [],
            transferencias ?? []);

    private static Entrada NovaEntrada(DateOnly data, decimal valor, Pessoa pessoa = Pessoa.Ari) =>
        Entrada.Criar(data, TipoEntrada.SalarioFixo, valor, pessoa);

    private static Saida NovaSaida(
        DateOnly data,
        decimal valor,
        FormaPagamento forma,
        Pessoa? pessoa = Pessoa.Ari,
        DateOnly? faturaVencimento = null,
        int? cofrinhoId = null) =>
        Saida.Criar(data, 1, "Mercado", valor, forma, pessoa, cofrinhoId: cofrinhoId, faturaVencimento: faturaVencimento);

    // ---------- Critérios de aceite ----------

    [Fact]
    public void CA01_AriGuarda200NoCofrinho_Conta800Cofrinho200ETotalDoCasalContinua1000()
    {
        var cofrinho = Cofrinho.Criar("Ari - Guardado", TitularCofrinho.Ari, null, 0m, 0m);
        var depositos = new[] { DepositoCofrinho.Criar(DentroDoLimite, 200m, cofrinho.Id, Pessoa.Ari) };

        var contaAri = Saldo(Pessoa.Ari, 1000m, depositos: depositos);
        var saldoCofrinho = SaldoCofrinhoCalculator.Calcular(cofrinho, depositos, [], DataLimite).Saldo;

        Assert.Equal(800m, contaAri);
        Assert.Equal(200m, saldoCofrinho);
        Assert.Equal(1000m, contaAri + saldoCofrinho);
    }

    [Fact]
    public void CA03_AsafeTransfere300ParaAri_Ari800Asafe200ETotalDoCasalContinua1000()
    {
        var transferencias = new[]
        {
            Transferencia.Criar(DentroDoLimite, 300m, "Ajuda", Pessoa.Asafe, Pessoa.Ari),
        };

        var contaAri = Saldo(Pessoa.Ari, 500m, transferencias: transferencias);
        var contaAsafe = Saldo(Pessoa.Asafe, 500m, transferencias: transferencias);

        Assert.Equal(800m, contaAri);
        Assert.Equal(200m, contaAsafe);
        Assert.Equal(500m + 500m, contaAri + contaAsafe);
    }

    // ---------- Itens da fórmula (RN-02) ----------

    [Fact]
    public void RN02_SemMovimentos_SaldoEhOSaldoInicial()
    {
        Assert.Equal(1234.56m, Saldo(Pessoa.Ari, 1234.56m));
    }

    [Fact]
    public void RN02_EntradasDaPessoa_SomamAoSaldo()
    {
        var entradas = new[]
        {
            NovaEntrada(DentroDoLimite, 2500.10m),
            NovaEntrada(DentroDoLimite, 99.90m),
            NovaEntrada(DentroDoLimite, 700m, Pessoa.Asafe),
        };

        Assert.Equal(3600m, Saldo(Pessoa.Ari, 1000m, entradas: entradas));
    }

    [Theory]
    [InlineData(FormaPagamento.Pix)]
    [InlineData(FormaPagamento.Debito)]
    [InlineData(FormaPagamento.Vr)]
    [InlineData(FormaPagamento.Vt)]
    public void RN02_SaidaDaPessoaPorFormaDeConta_SubtraiDoSaldo(FormaPagamento forma)
    {
        var saidas = new[] { NovaSaida(DentroDoLimite, 150.25m, forma) };

        Assert.Equal(849.75m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
    }

    [Fact]
    public void RN02_CreditoComVencimentoDaFaturaAteALimite_SubtraiDoSaldo()
    {
        var saidas = new[]
        {
            NovaSaida(new DateOnly(2027, 5, 20), 300m, FormaPagamento.Credito, faturaVencimento: new DateOnly(2027, 6, 30)),
        };

        Assert.Equal(700m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
    }

    [Fact]
    public void RN02_CreditoComVencimentoDaFaturaDepoisDaLimite_NaoSubtraiMesmoComCompraAntes()
    {
        var saidas = new[]
        {
            NovaSaida(new DateOnly(2027, 6, 25), 300m, FormaPagamento.Credito, faturaVencimento: new DateOnly(2027, 7, 10)),
        };

        Assert.Equal(1000m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
    }

    [Fact]
    public void RN02_CreditoSemFaturaVencimento_UsaADataDaSaida()
    {
        var saidas = new[]
        {
            NovaSaida(DentroDoLimite, 120m, FormaPagamento.Credito),
            NovaSaida(DepoisDoLimite, 80m, FormaPagamento.Credito),
        };

        Assert.Equal(880m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
    }

    [Fact]
    public void RN03_DepositoComOrigemNaPessoa_SubtraiDoSaldo()
    {
        var depositos = new[]
        {
            DepositoCofrinho.Criar(DentroDoLimite, 200m, 1, Pessoa.Ari),
            DepositoCofrinho.Criar(DentroDoLimite, 50m, 1, Pessoa.Asafe),
        };

        Assert.Equal(800m, Saldo(Pessoa.Ari, 1000m, depositos: depositos));
        Assert.Equal(950m, Saldo(Pessoa.Asafe, 1000m, depositos: depositos));
    }

    [Fact]
    public void RN05_TransferenciaRecebida_SomaAoSaldo()
    {
        var transferencias = new[] { Transferencia.Criar(DentroDoLimite, 300m, "Ajuda", SentidoTransferencia.AsafeParaAri) };

        Assert.Equal(1300m, Saldo(Pessoa.Ari, 1000m, transferencias: transferencias));
    }

    [Fact]
    public void RN05_TransferenciaEnviada_SubtraiDoSaldo()
    {
        var transferencias = new[] { Transferencia.Criar(DentroDoLimite, 300m, "Ajuda", SentidoTransferencia.AriParaAsafe) };

        Assert.Equal(700m, Saldo(Pessoa.Ari, 1000m, transferencias: transferencias));
    }

    // ---------- O que não altera a conta ----------

    [Theory]
    [InlineData(FormaPagamento.ADefinir)]
    [InlineData(FormaPagamento.BoletoDebitoAuto)]
    [InlineData(FormaPagamento.Dinheiro)]
    public void RN02_SaidaSemResponsavel_NaoAlteraAConta(FormaPagamento forma)
    {
        var saidas = new[] { NovaSaida(DentroDoLimite, 588.56m, forma) };

        Assert.Equal(1000m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
        Assert.Equal(1000m, Saldo(Pessoa.Asafe, 1000m, saidas: saidas));
    }

    [Fact]
    public void RN02_SaidaPagaComCofrinho_NaoAlteraAConta()
    {
        var saidas = new[] { NovaSaida(DentroDoLimite, 50m, FormaPagamento.Cofrinho, cofrinhoId: 1) };

        Assert.Equal(1000m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
    }

    [Fact]
    public void RN02_SaidaDeOutraPessoa_NaoAlteraAConta()
    {
        var saidas = new[]
        {
            NovaSaida(DentroDoLimite, 100m, FormaPagamento.Pix, Pessoa.Asafe),
            NovaSaida(DentroDoLimite, 200m, FormaPagamento.Credito, Pessoa.Asafe),
        };

        Assert.Equal(1000m, Saldo(Pessoa.Ari, 1000m, saidas: saidas));
        Assert.Equal(700m, Saldo(Pessoa.Asafe, 1000m, saidas: saidas));
    }

    // ---------- Data limite ----------

    [Fact]
    public void RN02_MovimentosDepoisDaDataLimite_SaoIgnorados()
    {
        var resultado = Saldo(
            Pessoa.Ari,
            1000m,
            entradas: [NovaEntrada(DepoisDoLimite, 500m)],
            saidas: [NovaSaida(DepoisDoLimite, 100m, FormaPagamento.Pix)],
            depositos: [DepositoCofrinho.Criar(DepoisDoLimite, 200m, 1, Pessoa.Ari)],
            transferencias:
            [
                Transferencia.Criar(DepoisDoLimite, 300m, "Ida", SentidoTransferencia.AriParaAsafe),
                Transferencia.Criar(DepoisDoLimite, 50m, "Volta", SentidoTransferencia.AsafeParaAri),
            ]);

        Assert.Equal(1000m, resultado);
    }

    [Fact]
    public void RN02_MovimentosNaPropriaDataLimite_EntramNoSaldo()
    {
        var resultado = Saldo(
            Pessoa.Ari,
            1000m,
            entradas: [NovaEntrada(DataLimite, 500m)],
            saidas: [NovaSaida(DataLimite, 100m, FormaPagamento.Debito)],
            depositos: [DepositoCofrinho.Criar(DataLimite, 200m, 1, Pessoa.Ari)],
            transferencias: [Transferencia.Criar(DataLimite, 50m, "Volta", SentidoTransferencia.AsafeParaAri)]);

        Assert.Equal(1250m, resultado);
    }

    [Fact]
    public void RN02_MovimentosDeVariosAnos_AcumulamAteADataLimiteDeQualquerAno()
    {
        var entradas = new[]
        {
            NovaEntrada(new DateOnly(2031, 12, 31), 100m),
            NovaEntrada(new DateOnly(2032, 1, 1), 200m),
            NovaEntrada(new DateOnly(2032, 1, 2), 400m),
        };
        var saidas = new[]
        {
            NovaSaida(new DateOnly(2031, 12, 20), 30m, FormaPagamento.Credito, faturaVencimento: new DateOnly(2032, 1, 5)),
        };

        Assert.Equal(1300m, Saldo(Pessoa.Ari, 1000m, entradas: entradas, saidas: saidas, dataLimite: new DateOnly(2032, 1, 1)));
        Assert.Equal(1670m, Saldo(Pessoa.Ari, 1000m, entradas: entradas, saidas: saidas, dataLimite: new DateOnly(2032, 1, 5)));
    }
}
