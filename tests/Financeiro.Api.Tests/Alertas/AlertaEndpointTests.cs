using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Alertas;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Entradas;
using Financeiro.Application.Faturas;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Tests.Fakes;
using Financeiro.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Alertas;

/// <summary>
/// T-34: <c>GET /alertas</c> contra o banco <c>financeiro_test</c>, com o <see cref="FakeClock"/> no lugar do relógio real
/// (RF-19, RN-17, RN-19, PA-11, B-12, CA-19, D-10 a D-13, D-46). Dados fictícios (C-23).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class AlertaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;

    private static readonly DateOnly Hoje = new(2027, 1, 11);

    private readonly FakeClock _clock = new(Hoje);
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database, _clock).EnsureTestDatabase();
        _client = _factory.CreateClient();

        // Saldo folgado, para os testes de conta e de fatura não gerarem alerta de saldo negativo.
        await Configurar(10_000m, 10_000m);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task RF19_SemAlertas_Devolve200ComListaVazia() => Assert.Empty(await Alertas());

    // Contas fixas (RN-17, PA-11)

    /// <summary>CA-19: vencida em 10/01 e pendente em 11/01, alerta vermelho; marcada como paga (T-26), ele some.</summary>
    [Fact]
    public async Task CA19_ContaFixaVencida_AlertaVermelho_EPagaOAlertaSome()
    {
        var internet = await ContaFixa("Internet", new DateOnly(2027, 1, 10));

        Assert.Equal(
            new AlertaResponse(
                "vencida", "A conta \"Internet\" venceu em 10/01/2027 e não foi paga.", new DateOnly(2027, 1, 10),
                SaidaId: internet, CartaoId: null, MesReferencia: null, Pessoa: null, CofrinhoId: null),
            Assert.Single(await Alertas()));

        await Pagar($"/api/saidas/{internet}/pagar", new PagarSaidaRequest(Hoje));

        Assert.Empty(await Alertas());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task CA19_ContaFixaQueVenceHojeOuEmAte3Dias_AlertaAmarelo(int dias)
    {
        var id = await ContaFixa("Internet", Hoje.AddDays(dias));

        var alerta = Assert.Single(await Alertas());

        Assert.Equal(("vence-em-breve", Hoje.AddDays(dias), id), (alerta.Tipo, alerta.Vencimento, alerta.SaidaId));
    }

    [Fact]
    public async Task PA11_ContaFixaQueVenceEm4Dias_NaoAlerta_AteODiaSeguinte()
    {
        await ContaFixa("Internet", Hoje.AddDays(4));
        Assert.Empty(await Alertas());

        // O "hoje" vem do relógio injetado em cada chamada (C-30).
        _clock.Today = Hoje.AddDays(1);

        Assert.Equal("vence-em-breve", Assert.Single(await Alertas()).Tipo);
    }

    [Fact]
    public async Task B12_ContaFixaADefinir_TambemAlerta()
    {
        var luz = await ContaFixa("Luz", Hoje.AddDays(-1), FormaPagamento.ADefinir);

        var alerta = Assert.Single(await Alertas());

        Assert.Equal(("vencida", luz), (alerta.Tipo, alerta.SaidaId));
    }

    [Fact]
    public async Task D13_SaidaAvulsaComVencimento_NaoAlerta()
    {
        await Lancar("/api/saidas", new SaidaRequest(
            Hoje, CategoriaCasa, "Presente", 50m, FormaPagamento.Pix, Pessoa.Ari, Vencimento: Hoje.AddDays(-2)));

        Assert.Empty(await Alertas());
    }

    // Faturas (RN-17, D-10, D-11)

    /// <summary>A conta fixa no crédito, vencida em 02/01, não alerta como conta: só a fatura, que vence em 10/01.</summary>
    [Fact]
    public async Task RN17_ContaFixaNoCredito_AlertaSoPelaFatura()
    {
        var cartao = await CriarCartao(3, 10);
        await ContaFixa("Streaming", new DateOnly(2027, 1, 2), FormaPagamento.Credito, cartao);

        Assert.Equal(
            new AlertaResponse(
                "vencida", "A fatura de 01/2027 do cartão \"Teste\" venceu em 10/01/2027 e não foi paga.",
                new DateOnly(2027, 1, 10),
                SaidaId: null, cartao, MesReferencia: new DateOnly(2027, 1, 1), Pessoa: null, CofrinhoId: null),
            Assert.Single(await Alertas()));
    }

    [Fact]
    public async Task RN17_FaturaVencida_AlertaUmaVez_EPagaOAlertaSome()
    {
        var cartao = await CriarCartao(3, 10);
        await Comprar(cartao, new DateOnly(2027, 1, 2));
        await Comprar(cartao, new DateOnly(2027, 1, 3));
        Assert.Equal("vencida", Assert.Single(await Alertas()).Tipo);

        await Pagar($"/api/cartoes/{cartao}/faturas/2027-01/pagar", new PagarFaturaRequest(Hoje));

        Assert.Empty(await Alertas());
    }

    /// <summary>PA-11: a fatura vence em 14/01 (3 dias, amarelo) ou em 15/01 (4 dias, sem alerta).</summary>
    [Fact]
    public async Task PA11_FaturaQueVenceEm3Dias_AlertaAmarelo_EEm4Dias_NaoAlerta()
    {
        var em3Dias = await CriarCartao(5, 14, "Em 3 dias");
        var em4Dias = await CriarCartao(5, 15, "Em 4 dias");
        await Comprar(em3Dias, new DateOnly(2027, 1, 4));
        await Comprar(em4Dias, new DateOnly(2027, 1, 4));

        var alerta = Assert.Single(await Alertas());

        Assert.Equal(("vence-em-breve", em3Dias), (alerta.Tipo, alerta.CartaoId));
    }

    /// <summary>D-46: a fatura de dezembro que vence em janeiro traz o mês de referência, e o pagamento dele tira o alerta.</summary>
    [Fact]
    public async Task RN17_FaturaQueFechaNoAnoAnterior_UsaOMesDeReferencia()
    {
        var cartao = await CriarCartao(25, 5);
        await Comprar(cartao, new DateOnly(2026, 12, 20));
        Assert.Equal(new DateOnly(2026, 12, 1), Assert.Single(await Alertas()).MesReferencia);

        await Pagar($"/api/cartoes/{cartao}/faturas/2026-12/pagar", new PagarFaturaRequest(Hoje));

        Assert.Empty(await Alertas());
    }

    [Fact]
    public async Task D10_CartaoSemDias_NaoAlerta()
    {
        var cartao = await CriarCartao(null, null);
        await Comprar(cartao, new DateOnly(2027, 1, 2));

        Assert.Empty(await Alertas());
    }

    // Saldo negativo (RN-19)

    /// <summary>RN-19: só o que saiu até hoje conta; a conta de série passa pelo bloqueio e deixa o saldo negativo.</summary>
    [Theory]
    [InlineData(Pessoa.Ari, "O saldo da conta de Ari está negativo.")]
    [InlineData(Pessoa.Asafe, "O saldo da conta de Asafe está negativo.")]
    public async Task CA22_RN19_SaldoNegativoDaPessoaAteHoje_Alerta(Pessoa pessoa, string mensagem)
    {
        await Configurar(100m, 100m);
        var conta = await ContaFixa("Aluguel", Hoje.AddDays(1), pessoa: pessoa, valor: 100.01m);
        await Pagar($"/api/saidas/{conta}/pagar", new PagarSaidaRequest(Hoje));
        Assert.Empty(await Alertas());

        _clock.Today = Hoje.AddDays(1);

        Assert.Equal(
            new AlertaResponse(
                "saldo-negativo", mensagem, Vencimento: null,
                SaidaId: null, CartaoId: null, MesReferencia: null, pessoa, CofrinhoId: null),
            Assert.Single(await Alertas()));
    }

    [Fact]
    public async Task RN19_EntradaDepoisDeHoje_NaoTiraOAlerta_ESaldoZeroNaoAlerta()
    {
        await Configurar(100m, 0m);
        var conta = await ContaFixa("Aluguel", Hoje, valor: 150m);
        await Pagar($"/api/saidas/{conta}/pagar", new PagarSaidaRequest(Hoje));
        await Lancar("/api/entradas", new EntradaRequest(Hoje.AddDays(1), TipoEntrada.SalarioFixo, 50m, Pessoa.Ari, null));

        Assert.Equal(Pessoa.Ari, Assert.Single(await Alertas()).Pessoa);

        _clock.Today = Hoje.AddDays(1);

        Assert.Empty(await Alertas());
    }

    [Fact]
    public async Task RN19_CofrinhoComSaldoNegativo_AlertaComOId()
    {
        var cofrinho = await CofrinhoNegativo();

        var alerta = Assert.Single(await Alertas());

        Assert.Equal(("saldo-negativo", cofrinho, null), (alerta.Tipo, alerta.CofrinhoId, alerta.Pessoa));
    }

    // Ordem e carga dos dados (D-46)

    [Fact]
    public async Task RF19_Ordem_VencidasDepoisVenceEmBreveDepoisSaldoNegativo_PorData()
    {
        await Configurar(0m, 0m);
        var cofrinho = await CofrinhoNegativo();
        var breve = await ContaFixa("Breve", Hoje.AddDays(2));
        var hoje = await ContaFixa("Hoje", Hoje, pessoa: Pessoa.Asafe);
        var cartao = await CriarCartao(3, 10);
        await Comprar(cartao, new DateOnly(2027, 1, 2));
        var empateA = await ContaFixa("Z", new DateOnly(2027, 1, 10));
        var empateB = await ContaFixa("A", new DateOnly(2027, 1, 10));
        var antiga = await ContaFixa("Antiga", new DateOnly(2026, 12, 20));

        var alertas = await Alertas();

        Assert.Equal(
            [
                new("vencida", antiga, null, null, null),
                new("vencida", empateA, null, null, null),
                new("vencida", empateB, null, null, null),
                new("vencida", null, cartao, null, null),
                new("vence-em-breve", hoje, null, null, null),
                new("vence-em-breve", breve, null, null, null),
                new("saldo-negativo", null, null, Pessoa.Ari, null),
                new("saldo-negativo", null, null, Pessoa.Asafe, null),
                new("saldo-negativo", null, null, null, cofrinho),
            ],
            alertas.Select(a => new Resumo(a.Tipo, a.SaidaId, a.CartaoId, a.Pessoa, a.CofrinhoId)));
    }

    /// <summary>D-46: do futuro, o banco só devolve as contas pendentes e as faturas que vencem até hoje + 3 dias.</summary>
    [Fact]
    public async Task D46_CargaDasSaidas_NaoTrazOFuturoQueNaoAlerta()
    {
        var passada = await ContaFixa("Passada", new DateOnly(2025, 6, 10));
        await Pagar($"/api/saidas/{passada}/pagar", new PagarSaidaRequest(Hoje));
        await ContaFixa("No limite", Hoje.AddDays(3));
        var pagaAdiantada = await ContaFixa("Paga adiantada", Hoje.AddDays(3));
        await Pagar($"/api/saidas/{pagaAdiantada}/pagar", new PagarSaidaRequest(Hoje));
        await ContaFixa("Depois do limite", Hoje.AddDays(4));
        var cartao = await CriarCartao(5, 14);
        await Comprar(cartao, new DateOnly(2027, 1, 4), "Fatura no limite");
        await Comprar(cartao, new DateOnly(2027, 1, 6), "Fatura de fevereiro");

        using var scope = _factory.Services.CreateScope();
        var saidas = await scope.ServiceProvider.GetRequiredService<ISaidaParaAlertaRepository>()
            .ListParaAlertasAsync(Hoje, Hoje.AddDays(3));

        Assert.Equal(["Passada", "Fatura no limite", "No limite"], saidas.Select(s => s.Descricao));
    }

    /// <summary>C-30: fora dos testes, o relógio injetado é o real.</summary>
    [Fact]
    public async Task C30_SemRelogioDeTeste_AApiUsaOSystemClock()
    {
        await using var factory = new TestApiFactory(database);

        Assert.IsType<SystemClock>(factory.Services.GetRequiredService<IClock>());
    }

    private sealed record Resumo(string Tipo, int? SaidaId, int? CartaoId, Pessoa? Pessoa, int? CofrinhoId);

    private async Task Configurar(decimal saldoAri, decimal saldoAsafe)
    {
        var response = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2025, saldoAri, saldoAsafe));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Série recorrente de um mês só, que gera uma saída; devolve o id dela.</summary>
    private async Task<int> ContaFixa(
        string descricao,
        DateOnly vencimento,
        FormaPagamento forma = FormaPagamento.Pix,
        int? cartaoId = null,
        int? cofrinhoId = null,
        Pessoa pessoa = Pessoa.Ari,
        decimal valor = 120m)
    {
        await Lancar("/api/saidas", new SaidaRequest(
            vencimento, CategoriaCasa, descricao, valor, forma,
            forma == FormaPagamento.Pix ? pessoa : null, cartaoId, cofrinhoId,
            Vencimento: vencimento, Recorrencia: new RecorrenciaRequest("mensal", vencimento)));
        var saidas = await _client.GetFromJsonAsync<List<SaidaResponse>>(
            $"/api/saidas?ano={vencimento.Year}&mes={vencimento.Month}");
        return Assert.Single(saidas!, s => s.Descricao == descricao).Id;
    }

    /// <summary>Cofrinho de 10 com uma conta de série de 120 já paga: alerta só pelo saldo.</summary>
    private async Task<int> CofrinhoNegativo()
    {
        var response = await Lancar("/api/cofrinhos", new CriarCofrinhoRequest("Teste", TitularCofrinho.Ari, null, 10m, 0m));
        var cofrinho = (await response.Content.ReadFromJsonAsync<CofrinhoResponse>())!.Id;
        var conta = await ContaFixa("Curso", Hoje, FormaPagamento.Cofrinho, cofrinhoId: cofrinho);
        await Pagar($"/api/saidas/{conta}/pagar", new PagarSaidaRequest(Hoje));
        return cofrinho;
    }

    private async Task<int> CriarCartao(int? diaFechamento, int? diaVencimento, string nome = "Teste")
    {
        var response = await Lancar("/api/cartoes", new CriarCartaoRequest(nome, Pessoa.Ari, diaFechamento, diaVencimento));
        return (await response.Content.ReadFromJsonAsync<CartaoResponse>())!.Id;
    }

    private Task Comprar(int cartaoId, DateOnly data, string descricao = "Mercado") =>
        Lancar("/api/saidas", new SaidaRequest(
            data, CategoriaCasa, descricao, 80m, FormaPagamento.Credito, CartaoId: cartaoId));

    private async Task<HttpResponseMessage> Lancar<T>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return response;
    }

    private async Task Pagar<T>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<List<AlertaResponse>> Alertas()
    {
        var response = await _client.GetAsync("/api/alertas");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<AlertaResponse>>())!;
    }
}
