using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class SaldoGuardTests
{
    private static readonly DateOnly Dia = new(2027, 6, 10);

    private static MovimentosRegistrados Movimentos(
        decimal saldoAri = 0m,
        decimal saldoAsafe = 0m,
        Entrada[]? entradas = null,
        Saida[]? saidas = null,
        DepositoCofrinho[]? depositos = null,
        Transferencia[]? transferencias = null) =>
        new(saldoAri, saldoAsafe, entradas ?? [], saidas ?? [], depositos ?? [], transferencias ?? []);

    private static Saida NovaSaida(
        decimal valor,
        FormaPagamento forma,
        Pessoa? pessoa,
        DateOnly? data = null,
        int? serieId = null) =>
        Saida.Criar(data ?? Dia, 1, "Mercado", valor, forma, pessoa, serieId: serieId);

    // ---------- Critérios de aceite ----------

    [Fact]
    public void CA21_ContaDoAsafeCom100_SaidaDe150PorPix_EhRecusadaInformandoSaldoNegativo()
    {
        var movimentos = Movimentos(saldoAsafe: 100m);
        var saida = NovaSaida(150m, FormaPagamento.Pix, Pessoa.Asafe);

        var erro = Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarSaida(saida, null, movimentos));

        Assert.Contains("ficaria negativo", erro.Message);
        Assert.Contains("conta de Asafe", erro.Message);
    }

    [Fact]
    public void CA22_ContaDoAsafeNegativa_RecusaNovaSaida()
    {
        var movimentos = Movimentos(saldoAsafe: -10m);

        Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarSaida(NovaSaida(1m, FormaPagamento.Debito, Pessoa.Asafe), null, movimentos));
    }

    [Fact]
    public void CA22_ContaDoAsafeNegativa_RecusaNovoDepositoEmCofrinho()
    {
        var movimentos = Movimentos(saldoAsafe: -10m);
        var deposito = DepositoCofrinho.Criar(Dia, 1m, 1, Pessoa.Asafe);

        var erro = Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarDeposito(deposito, movimentos));

        Assert.Contains("conta de Asafe", erro.Message);
    }

    [Fact]
    public void CA22_ContaDoAsafeNegativa_RecusaTransferenciaQueSaiDela()
    {
        var movimentos = Movimentos(saldoAri: 1000m, saldoAsafe: -10m);
        var transferencia = Transferencia.Criar(Dia, 1m, "Ajuda", Pessoa.Asafe, Pessoa.Ari);

        var erro = Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarTransferencia(transferencia, movimentos));

        Assert.Contains("conta de Asafe", erro.Message);
    }

    [Fact]
    public void CA23_ContaDaAriCom0_CompraDe80NoCredito_EhAceita()
    {
        var movimentos = Movimentos(saldoAri: 0m);
        var compra = Saida.Criar(Dia, 1, "Farmácia", 80m, FormaPagamento.Credito, Pessoa.Ari,
            cartaoId: 1, faturaVencimento: Dia);

        SaldoGuard.ValidarSaida(compra, null, movimentos);
    }

    // ---------- RN-19: limites e exceções ----------

    [Fact]
    public void RN19_SaidaQueDeixaSaldoExatamenteZero_EhAceita()
    {
        var movimentos = Movimentos(saldoAsafe: 100m);

        SaldoGuard.ValidarSaida(NovaSaida(100m, FormaPagamento.Pix, Pessoa.Asafe), null, movimentos);
    }

    [Fact]
    public void RN19_SaidaGeradaPorSerie_NaoEhBloqueada()
    {
        var movimentos = Movimentos(saldoAsafe: 0m);

        SaldoGuard.ValidarSaida(NovaSaida(500m, FormaPagamento.Pix, Pessoa.Asafe, serieId: 7), null, movimentos);
    }

    [Theory]
    [InlineData(FormaPagamento.ADefinir)]
    [InlineData(FormaPagamento.BoletoDebitoAuto)]
    [InlineData(FormaPagamento.Dinheiro)]
    public void RN19_SaidaSemResponsavel_NaoEhBloqueada(FormaPagamento forma)
    {
        var movimentos = Movimentos(saldoAri: -50m, saldoAsafe: -50m);

        SaldoGuard.ValidarSaida(NovaSaida(500m, forma, Pessoa.Asafe), null, movimentos);
    }

    [Fact]
    public void RN19_SaidaPagaComCofrinhoSemSaldoSuficiente_EhRecusada()
    {
        var cofrinho = Cofrinho.Criar("Asafe - Viagem", TitularCofrinho.Asafe, null, 30m, 0m);
        var movimentos = Movimentos(saldoAsafe: 1000m);
        var saida = Saida.CriarPagaComCofrinho(Dia, 1, "Passagem", 50m, cofrinho);

        var erro = Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarSaida(saida, cofrinho, movimentos));

        Assert.Contains("cofrinho \"Asafe - Viagem\"", erro.Message);
        Assert.Contains("ficaria negativo", erro.Message);
    }

    [Fact]
    public void RN19_SaidaPagaComCofrinhoComSaldoSuficiente_EhAceita()
    {
        var cofrinho = Cofrinho.Criar("Asafe - Viagem", TitularCofrinho.Asafe, null, 30m, 0m);
        var movimentos = Movimentos(depositos: [DepositoCofrinho.Criar(Dia, 20m, cofrinho.Id, Pessoa.Asafe)]);
        var saida = Saida.CriarPagaComCofrinho(Dia, 1, "Passagem", 50m, cofrinho);

        SaldoGuard.ValidarSaida(saida, cofrinho, movimentos);
    }

    [Fact]
    public void RN19_DepositoQueDeixariaContaNegativa_EhRecusado()
    {
        var movimentos = Movimentos(saldoAri: 100m);
        var deposito = DepositoCofrinho.Criar(Dia, 100.01m, 1, Pessoa.Ari);

        var erro = Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarDeposito(deposito, movimentos));

        Assert.Contains("conta de Ari", erro.Message);
    }

    [Fact]
    public void RN19_TransferenciaSoOlhaQuemEnvia()
    {
        var movimentos = Movimentos(saldoAri: 300m, saldoAsafe: -1000m);

        SaldoGuard.ValidarTransferencia(Transferencia.Criar(Dia, 300m, "Ajuda", Pessoa.Ari, Pessoa.Asafe), movimentos);
    }

    // ---------- RN-19: saldo acumulado até o mês do lançamento ----------

    [Fact]
    public void RN19_SaldoConsideraMovimentosAteOFimDoMesDoLancamento()
    {
        // Entrada no último dia de junho cobre uma saída do dia 10 de junho.
        var movimentos = Movimentos(entradas: [Entrada.Criar(new DateOnly(2027, 6, 30), TipoEntrada.SalarioFixo, 100m, Pessoa.Asafe)]);

        SaldoGuard.ValidarSaida(NovaSaida(100m, FormaPagamento.Pix, Pessoa.Asafe), null, movimentos);
    }

    [Fact]
    public void RN19_SaldoIgnoraEntradaDeMesSeguinte()
    {
        var movimentos = Movimentos(entradas: [Entrada.Criar(new DateOnly(2027, 7, 1), TipoEntrada.SalarioFixo, 100m, Pessoa.Asafe)]);

        Assert.Throws<RegraDeNegocioException>(() =>
            SaldoGuard.ValidarSaida(NovaSaida(100m, FormaPagamento.Pix, Pessoa.Asafe), null, movimentos));
    }

    [Fact]
    public void RN19_SaldoIgnoraSaidaJaLancadaEmMesSeguinte()
    {
        var movimentos = Movimentos(
            saldoAsafe: 100m,
            saidas: [NovaSaida(100m, FormaPagamento.Pix, Pessoa.Asafe, data: new DateOnly(2027, 7, 5))]);

        SaldoGuard.ValidarSaida(NovaSaida(100m, FormaPagamento.Pix, Pessoa.Asafe), null, movimentos);
    }

    [Fact]
    public void RN19_SaldoSomaMovimentosDeAnosAnteriores()
    {
        var movimentos = Movimentos(
            saldoAsafe: 0m,
            entradas: [Entrada.Criar(new DateOnly(2026, 12, 20), TipoEntrada.SalarioFixo, 200m, Pessoa.Asafe)]);

        SaldoGuard.ValidarSaida(NovaSaida(200m, FormaPagamento.Pix, Pessoa.Asafe, data: new DateOnly(2027, 1, 5)), null, movimentos);
    }
}
