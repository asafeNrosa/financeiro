using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;
using Financeiro.Domain.Tests.Fakes;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>T-26: marcar conta fixa como paga (RF-08, RN-17, B-12, PA-12, D-12, D-36).</summary>
public class MarcarComoPagaTests
{
    private const int SerieId = 7;
    private static readonly DateOnly Vencimento = new(2027, 1, 10);
    private static readonly DateOnly Hoje = new(2027, 1, 11);

    private static Saida ContaFixa(FormaPagamento forma = FormaPagamento.Pix, Pessoa? pessoa = Pessoa.Ari, int? cartaoId = null) =>
        Saida.Criar(
            Vencimento, 1, "Internet", 120m, forma, pessoa, cartaoId: cartaoId,
            vencimento: Vencimento, serieId: SerieId, numeroParcela: 1);

    [Fact]
    public void RF08_MarcarComoPaga_MudaSoASituacaoEADataDePagamento()
    {
        var conta = ContaFixa();

        conta.MarcarComoPaga(new DateOnly(2027, 1, 9));

        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
        Assert.Equal(new DateOnly(2027, 1, 9), conta.DataPagamento);
        Assert.Equal(Vencimento, conta.Data);
        Assert.Equal(Vencimento, conta.Vencimento);
        Assert.Equal(120m, conta.Valor);
        Assert.Equal(FormaPagamento.Pix, conta.FormaPagamento);
        Assert.Equal(Pessoa.Ari, conta.Pessoa);
        Assert.Equal(SerieId, conta.SerieId);
    }

    [Theory]
    [InlineData(FormaPagamento.Debito)]
    [InlineData(FormaPagamento.BoletoDebitoAuto)]
    [InlineData(FormaPagamento.Dinheiro)]
    public void RF08_ContaFixaEmOutrasFormas_PodeSerPaga(FormaPagamento forma)
    {
        var pessoa = forma == FormaPagamento.Debito ? Pessoa.Asafe : (Pessoa?)null;
        var conta = ContaFixa(forma, pessoa);

        conta.MarcarComoPaga(Vencimento);

        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
    }

    [Fact]
    public void RF08_ContaFixaPagaComCofrinho_PodeSerPaga()
    {
        var cofrinho = Cofrinho.Criar("Carro", TitularCofrinho.Ari, null, 0m, 0m);
        var conta = Saida.CriarPagaComCofrinho(
            Vencimento, 1, "Seguro", 90m, cofrinho, vencimento: Vencimento, serieId: SerieId, numeroParcela: 1);

        conta.MarcarComoPaga(Vencimento);

        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
    }

    [Fact]
    public void CA28_ContaFixaADefinir_NaoPodeSerPaga_PedeParaDefinirAForma_ENadaMuda()
    {
        var conta = ContaFixa(FormaPagamento.ADefinir, pessoa: null);

        var erro = Assert.Throws<RegraDeNegocioException>(() => conta.MarcarComoPaga(Hoje));

        Assert.Equal(Saida.DefinaAFormaDePagamentoMessage, erro.Message);
        Assert.Contains("forma de pagamento", erro.Message);
        Assert.Equal(SituacaoConta.Pendente, conta.Situacao);
        Assert.Null(conta.DataPagamento);
    }

    [Fact]
    public void D36_SaidaAvulsa_NaoPodeSerPaga_ENadaMuda()
    {
        var avulsa = Saida.Criar(Vencimento, 1, "Presente", 50m, FormaPagamento.Pix, Pessoa.Ari, vencimento: Vencimento);

        var erro = Assert.Throws<RegraDeNegocioException>(() => avulsa.MarcarComoPaga(Hoje));

        Assert.Equal(Saida.SoContaFixaPodeSerPagaMessage, erro.Message);
        Assert.Equal(SituacaoConta.Pendente, avulsa.Situacao);
        Assert.Null(avulsa.DataPagamento);
    }

    [Fact]
    public void D36_ContaFixaNoCredito_NaoPodeSerPaga_PorqueQuemEhPagaEhAFatura()
    {
        var conta = ContaFixa(FormaPagamento.Credito, cartaoId: 1);

        var erro = Assert.Throws<RegraDeNegocioException>(() => conta.MarcarComoPaga(Hoje));

        Assert.Equal(Saida.ContaNoCreditoPagaPelaFaturaMessage, erro.Message);
        Assert.Equal(SituacaoConta.Pendente, conta.Situacao);
        Assert.Null(conta.DataPagamento);
    }

    [Fact]
    public void D36_PagarDuasVezes_ComAMesmaData_NaoMudaNada_EComOutraData_CorrigeAData()
    {
        var conta = ContaFixa();
        conta.MarcarComoPaga(new DateOnly(2027, 1, 9));

        conta.MarcarComoPaga(new DateOnly(2027, 1, 9));
        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
        Assert.Equal(new DateOnly(2027, 1, 9), conta.DataPagamento);

        conta.MarcarComoPaga(new DateOnly(2027, 1, 8));
        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
        Assert.Equal(new DateOnly(2027, 1, 8), conta.DataPagamento);
    }

    // ---------- Conta paga editada para "A definir" (B-12, D-37) ----------

    [Fact]
    public void D37_ContaPaga_EditadaParaADefinir_Recusa422ComAMensagemDaB12_ENadaMuda()
    {
        var conta = ContaFixa();
        conta.MarcarComoPaga(new DateOnly(2027, 1, 9));
        var novosDados = Saida.Criar(
            Vencimento, 2, "Internet nova", 150m, FormaPagamento.ADefinir, null,
            vencimento: Vencimento, serieId: SerieId, numeroParcela: 1);

        var erro = Assert.Throws<RegraDeNegocioException>(() => conta.Editar(novosDados));

        Assert.Equal(Saida.DefinaAFormaDePagamentoMessage, erro.Message);
        Assert.Contains("forma de pagamento", erro.Message);
        Assert.Equal(FormaPagamento.Pix, conta.FormaPagamento);
        Assert.Equal(Pessoa.Ari, conta.Pessoa);
        Assert.Equal(1, conta.CategoriaId);
        Assert.Equal("Internet", conta.Descricao);
        Assert.Equal(120m, conta.Valor);
        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
        Assert.Equal(new DateOnly(2027, 1, 9), conta.DataPagamento);
    }

    [Fact]
    public void D37_ContaPendente_EditadaParaADefinir_EhAceita()
    {
        var conta = ContaFixa();
        var novosDados = Saida.Criar(
            Vencimento, 1, "Internet", 120m, FormaPagamento.ADefinir, null,
            vencimento: Vencimento, serieId: SerieId, numeroParcela: 1);

        conta.Editar(novosDados);

        Assert.Equal(FormaPagamento.ADefinir, conta.FormaPagamento);
        Assert.Null(conta.Pessoa);
        Assert.Equal(SituacaoConta.Pendente, conta.Situacao);
    }

    [Fact]
    public void D37_ContaPaga_EditadaParaOutraForma_ContinuaAceita()
    {
        var conta = ContaFixa();
        conta.MarcarComoPaga(new DateOnly(2027, 1, 9));
        var novosDados = Saida.Criar(
            Vencimento, 1, "Internet", 120m, FormaPagamento.Dinheiro, null,
            vencimento: Vencimento, serieId: SerieId, numeroParcela: 1);

        conta.Editar(novosDados);

        Assert.Equal(FormaPagamento.Dinheiro, conta.FormaPagamento);
        Assert.Equal(SituacaoConta.Paga, conta.Situacao);
        Assert.Equal(new DateOnly(2027, 1, 9), conta.DataPagamento);
    }

    /// <summary>D-12 e PA-12: a situação só alimenta alertas; o saldo da conta segue a regra do mês.</summary>
    [Fact]
    public void PA12_PagarNaoMudaOSaldoDaConta()
    {
        var conta = ContaFixa();
        decimal Saldo() => SaldoContaCalculator.Calcular(
            Pessoa.Ari, 500m, new DateOnly(2027, 1, 31), [], [conta], [], []);

        var antes = Saldo();
        conta.MarcarComoPaga(Hoje);

        Assert.Equal(380m, antes);
        Assert.Equal(antes, Saldo());
    }

    /// <summary>D-12 e PA-12: conta fixa paga com cofrinho; pagar não muda o saldo do cofrinho.</summary>
    [Fact]
    public void PA12_PagarNaoMudaOSaldoDoCofrinho()
    {
        var cofrinho = Cofrinho.Criar("Carro", TitularCofrinho.Ari, null, 300m, 0m);
        var conta = Saida.CriarPagaComCofrinho(
            Vencimento, 1, "Seguro", 90m, cofrinho, vencimento: Vencimento, serieId: SerieId, numeroParcela: 1);
        decimal Saldo() => SaldoCofrinhoCalculator.Calcular(cofrinho, [], [conta], new DateOnly(2027, 1, 31)).Saldo;

        var antes = Saldo();
        conta.MarcarComoPaga(Hoje);

        Assert.Equal(210m, antes);
        Assert.Equal(antes, Saldo());
    }

    /// <summary>RN-17: a conta que vence em breve também deixa de alertar depois de paga.</summary>
    [Fact]
    public void RN17_ContaQueVenceEmBreve_DepoisDePaga_NaoAlertaMais()
    {
        var clock = new FakeClock(new DateOnly(2027, 1, 8));
        var conta = ContaFixa();
        var movimentos = new MovimentosRegistrados(100_000m, 100_000m, [], [conta], [], []);

        Assert.Equal(TipoAlerta.VenceEmBreve, Assert.Single(AlertaCalculator.Calcular(clock.Hoje(), movimentos, [], [], [])).Tipo);

        conta.MarcarComoPaga(clock.Hoje());

        Assert.Empty(AlertaCalculator.Calcular(clock.Hoje(), movimentos, [], [], []));
    }
}
