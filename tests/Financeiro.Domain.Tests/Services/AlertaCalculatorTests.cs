using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;
using Financeiro.Domain.Tests.Fakes;

namespace Financeiro.Domain.Tests.Services;

public class AlertaCalculatorTests
{
    private const int SerieId = 7;

    // Saldo alto nas contas para que os testes de conta e fatura não gerem alerta de saldo negativo.
    private const decimal SaldoFolgado = 100_000m;

    private static readonly DateOnly Hoje = new(2027, 1, 11);

    private static MovimentosRegistrados Movimentos(
        Saida[]? saidas = null,
        decimal saldoAri = SaldoFolgado,
        decimal saldoAsafe = SaldoFolgado,
        Entrada[]? entradas = null,
        DepositoCofrinho[]? depositos = null,
        Transferencia[]? transferencias = null) =>
        new(saldoAri, saldoAsafe, entradas ?? [], saidas ?? [], depositos ?? [], transferencias ?? []);

    private static IReadOnlyList<Alerta> Calcular(
        FakeClock clock,
        MovimentosRegistrados movimentos,
        Cofrinho[]? cofrinhos = null,
        Cartao[]? cartoes = null,
        FaturaPagamento[]? pagamentos = null) =>
        AlertaCalculator.Calcular(clock.Hoje(), movimentos, cofrinhos ?? [], cartoes ?? [], pagamentos ?? []);

    private static Saida ContaFixa(
        DateOnly vencimento,
        FormaPagamento forma = FormaPagamento.Pix,
        string descricao = "Internet") =>
        Saida.Criar(
            new DateOnly(vencimento.Year, vencimento.Month, 1), 1, descricao, 120m, forma, Pessoa.Ari,
            vencimento: vencimento, serieId: SerieId, numeroParcela: 1);

    private static Cartao CartaoComDias(int id = 1) => ComId(Cartao.Criar("Nubank", Pessoa.Ari, 3, 10), id);

    private static T ComId<T>(T entidade, int id)
    {
        typeof(T).GetProperty("Id")!.SetValue(entidade, id);
        return entidade;
    }

    private static Saida CompraNoCredito(int cartaoId, DateOnly referencia, DateOnly faturaVencimento, int? serieId = null) =>
        Saida.Criar(
            referencia, 1, "Mercado", 80m, FormaPagamento.Credito, Pessoa.Ari, cartaoId: cartaoId,
            faturaReferencia: referencia, faturaVencimento: faturaVencimento, serieId: serieId);

    // ---------- Critério de aceite ----------

    [Fact]
    public void CA19_InternetVencidaEm10_01_PendenteEm11_01_GeraAlertaVermelho_EMarcadaComoPagaOAlertaSome()
    {
        var clock = new FakeClock(new DateOnly(2027, 1, 11));
        var internet = ContaFixa(new DateOnly(2027, 1, 10));
        var movimentos = Movimentos([internet]);

        var alerta = Assert.Single(Calcular(clock, movimentos));
        Assert.Equal(TipoAlerta.Vencida, alerta.Tipo);
        Assert.Equal(new DateOnly(2027, 1, 10), alerta.Vencimento);
        Assert.Equal("A conta \"Internet\" venceu em 10/01/2027 e não foi paga.", alerta.Mensagem);

        // T-26: o método real de marcar como paga (D-36), no lugar da reflexão.
        internet.MarcarComoPaga(new DateOnly(2027, 1, 11));

        Assert.Equal(SituacaoConta.Paga, internet.Situacao);
        Assert.Empty(Calcular(clock, movimentos));
    }

    // ---------- Conta fixa: vence em breve (PA-11) ----------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void RN17_ContaFixaQueVenceDeHojeAteTresDias_GeraAlertaAmarelo(int dias)
    {
        var vencimento = Hoje.AddDays(dias);

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos([ContaFixa(vencimento)])));

        Assert.Equal(TipoAlerta.VenceEmBreve, alerta.Tipo);
        Assert.Equal(vencimento, alerta.Vencimento);
        Assert.Contains("vence em", alerta.Mensagem);
    }

    [Fact]
    public void PA11_ContaFixaQueVenceEmQuatroDias_NaoGeraAlerta()
    {
        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos([ContaFixa(Hoje.AddDays(4))])));
    }

    // ---------- Conta fixa: casos sem alerta e "A definir" ----------

    [Fact]
    public void RN17_ContaFixaPagaEVencida_NaoGeraAlerta()
    {
        var conta = ContaFixa(Hoje.AddDays(-5));
        conta.MarcarComoPaga(Hoje.AddDays(-6));

        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos([conta])));
    }

    [Fact]
    public void B12_ContaFixaADefinirVencida_GeraAlertaVermelho()
    {
        var conta = ContaFixa(Hoje.AddDays(-1), FormaPagamento.ADefinir, "Luz");

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos([conta])));

        Assert.Equal(TipoAlerta.Vencida, alerta.Tipo);
        Assert.Contains("\"Luz\"", alerta.Mensagem);
    }

    [Fact]
    public void RN17_SaidaAvulsaComVencimentoPassado_NaoEhContaFixa_NaoGeraAlerta()
    {
        var avulsa = Saida.Criar(Hoje, 1, "Presente", 50m, FormaPagamento.Pix, Pessoa.Ari, vencimento: Hoje.AddDays(-2));

        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos([avulsa])));
    }

    [Fact]
    public void RN17_ContaFixaNoCreditoVencida_NaoGeraAlertaDeConta()
    {
        var conta = ContaFixa(Hoje.AddDays(-2), FormaPagamento.Credito);

        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos([conta])));
    }

    // ---------- Fatura ----------

    [Fact]
    public void RN17_FaturaVencidaSemPagamento_GeraAlertaVermelho()
    {
        var referencia = new DateOnly(2027, 1, 1);
        var vencimento = new DateOnly(2027, 1, 10);
        var compras = new[]
        {
            CompraNoCredito(1, referencia, vencimento),
            CompraNoCredito(1, referencia, vencimento),
        };

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos(compras), cartoes: [CartaoComDias(1)]));

        Assert.Equal(TipoAlerta.Vencida, alerta.Tipo);
        Assert.Equal(vencimento, alerta.Vencimento);
        Assert.Equal("A fatura de 01/2027 do cartão \"Nubank\" venceu em 10/01/2027 e não foi paga.", alerta.Mensagem);
    }

    [Fact]
    public void RN17_FaturaVencidaComPagamento_NaoGeraAlerta()
    {
        var referencia = new DateOnly(2027, 1, 1);
        var compra = CompraNoCredito(1, referencia, new DateOnly(2027, 1, 10));
        var pagamento = FaturaPagamento.Criar(1, referencia, new DateOnly(2027, 1, 9));

        Assert.Empty(Calcular(
            new FakeClock(Hoje), Movimentos([compra]), cartoes: [CartaoComDias(1)], pagamentos: [pagamento]));
    }

    [Fact]
    public void RN17_PagamentoDeOutroMes_NaoTiraOAlertaDaFatura()
    {
        var compra = CompraNoCredito(1, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10));
        var pagamento = FaturaPagamento.Criar(1, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 9));

        var alerta = Assert.Single(Calcular(
            new FakeClock(Hoje), Movimentos([compra]), cartoes: [CartaoComDias(1)], pagamentos: [pagamento]));

        Assert.Equal(TipoAlerta.Vencida, alerta.Tipo);
    }

    [Fact]
    public void PA11_FaturaQueVenceEmTresDias_GeraAlertaAmarelo()
    {
        var compra = CompraNoCredito(1, new DateOnly(2027, 1, 1), Hoje.AddDays(3));

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos([compra]), cartoes: [CartaoComDias(1)]));

        Assert.Equal(TipoAlerta.VenceEmBreve, alerta.Tipo);
    }

    [Fact]
    public void RN17_ContaFixaNoCreditoVencida_GeraSoOAlertaDaFatura()
    {
        var referencia = new DateOnly(2027, 1, 1);
        var conta = CompraNoCredito(1, referencia, new DateOnly(2027, 1, 10), serieId: SerieId);

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos([conta]), cartoes: [CartaoComDias(1)]));

        Assert.Contains("fatura", alerta.Mensagem);
    }

    [Fact]
    public void D10_CartaoSemDias_NaoGeraAlertaDeFatura()
    {
        var cartao = ComId(Cartao.Criar("Inter", Pessoa.Asafe, null, null), 2);
        var compra = CompraNoCredito(2, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 5));

        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos([compra]), cartoes: [cartao]));
    }

    // ---------- Saldo negativo (RN-19) ----------

    [Fact]
    public void CA22_RN19_ContaComSaldoNegativoAteHoje_GeraAlerta()
    {
        var saida = Saida.Criar(Hoje, 1, "Mercado", 150m, FormaPagamento.Pix, Pessoa.Asafe);

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos([saida], saldoAsafe: 100m)));

        Assert.Equal(TipoAlerta.SaldoNegativo, alerta.Tipo);
        Assert.Null(alerta.Vencimento);
        Assert.Equal("O saldo da conta de Asafe está negativo.", alerta.Mensagem);
    }

    [Fact]
    public void RN19_SaidaDepoisDeHoje_NaoEntraNoSaldoDoAlerta()
    {
        var saida = Saida.Criar(Hoje.AddDays(1), 1, "Mercado", 150m, FormaPagamento.Pix, Pessoa.Asafe);

        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos([saida], saldoAsafe: 100m)));
    }

    [Fact]
    public void RN19_ContaComSaldoZero_NaoGeraAlerta()
    {
        Assert.Empty(Calcular(new FakeClock(Hoje), Movimentos(saldoAri: 0m, saldoAsafe: 0m)));
    }

    [Fact]
    public void RN19_CofrinhoComSaldoNegativo_GeraAlerta()
    {
        var cofrinho = ComId(Cofrinho.Criar("Ari - Viagem", TitularCofrinho.Ari, "Viagem", 50m, 1000m), 3);
        var saida = Saida.Criar(Hoje, 1, "Passagem", 80m, FormaPagamento.Cofrinho, Pessoa.Ari, cofrinhoId: 3);

        var alerta = Assert.Single(Calcular(new FakeClock(Hoje), Movimentos([saida]), cofrinhos: [cofrinho]));

        Assert.Equal(TipoAlerta.SaldoNegativo, alerta.Tipo);
        Assert.Equal("O saldo do cofrinho \"Ari - Viagem\" está negativo.", alerta.Mensagem);
    }

    // ---------- Referência para a tela agir (D-46) ----------

    [Fact]
    public void RF19_CadaAlertaTrazSoAReferenciaDoQueOGerou()
    {
        var conta = ComId(ContaFixa(Hoje.AddDays(-1), FormaPagamento.ADefinir), 41);
        var compra = CompraNoCredito(5, new DateOnly(2026, 12, 1), Hoje.AddDays(1));
        var cofrinho = ComId(Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, 50m, 0m), 3);
        var saida = Saida.Criar(Hoje, 1, "Passagem", 80m, FormaPagamento.Cofrinho, Pessoa.Ari, cofrinhoId: 3);

        var alertas = Calcular(
            new FakeClock(Hoje),
            Movimentos([conta, compra, saida], saldoAsafe: -1m),
            cofrinhos: [cofrinho],
            cartoes: [CartaoComDias(5)]);

        Assert.Equal(
            [
                new ReferenciaDoAlerta(SaidaId: 41),
                new ReferenciaDoAlerta(CartaoId: 5, MesReferencia: new DateOnly(2026, 12, 1)),
                new ReferenciaDoAlerta(Pessoa: Pessoa.Asafe),
                new ReferenciaDoAlerta(CofrinhoId: 3),
            ],
            alertas.Select(a => a.Referencia));
    }
}
