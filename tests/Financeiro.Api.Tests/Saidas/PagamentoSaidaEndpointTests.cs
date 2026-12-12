using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Saidas;

/// <summary>
/// T-26: <c>POST /saidas/{id}/pagar</c>, marcar conta fixa como paga, contra o banco <c>financeiro_test</c>
/// (RF-08, RN-17, B-12, PA-12, CA-28, D-12, D-36). Usa as categorias e os cofrinhos da carga inicial.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class PagamentoSaidaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/saidas";
    private const int CategoriaCasa = 1;
    private const int CofrinhoAriDiaADia = 1;

    private static readonly DateOnly Janeiro1 = new(2027, 1, 1);
    private static readonly DateOnly Janeiro9 = new(2027, 1, 9);

    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database).EnsureTestDatabase();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    // ---------- Caminho feliz (RF-08) ----------

    [Fact]
    public async Task RF08_MarcarContaFixaComoPaga_Devolve200_ComSituacaoEDataDePagamento()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        var janeiro = serie.Saidas[0];

        var paga = await Pagar(janeiro.Id, Janeiro9);

        Assert.Equal(janeiro with { Situacao = SituacaoConta.Paga, DataPagamento = Janeiro9 }, paga);
        var lista = await Listar();
        Assert.Equal(paga, lista.Single(s => s.Id == janeiro.Id));
        // Só a ocorrência paga muda; as outras da série continuam pendentes.
        Assert.All(lista.Where(s => s.Id != janeiro.Id), s => Assert.Equal(SituacaoConta.Pendente, s.Situacao));
    }

    // ---------- Critério de aceite CA-28 (B-12) ----------

    [Fact]
    public async Task CA28_ContaFixaADefinir_Devolve422_PedeParaDefinirAFormaDePagamento_ENadaMuda()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.ADefinir, pessoa: null));
        var conta = serie.Saidas[0];

        var problem = await AssertRegra(await PostPagar(conta.Id, Janeiro9));

        Assert.Equal(Saida.DefinaAFormaDePagamentoMessage, problem.Detail);
        Assert.Contains("forma de pagamento", problem.Detail);
        Assert.Equal(serie.Saidas, await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.Saidas.SingleAsync(s => s.Id == conta.Id);
        Assert.Equal(SituacaoConta.Pendente, gravada.Situacao);
        Assert.Null(gravada.DataPagamento);
    }

    // ---------- Saldo inalterado (D-12, PA-12) ----------

    [Fact]
    public async Task PA12_PagarNaoMudaOSaldoDaConta()
    {
        await GravarConfiguracao(500m, 500m);
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        var fimDeJaneiro = new DateOnly(2027, 1, 31);

        var antes = await SaldoDaConta(Pessoa.Ari, fimDeJaneiro);
        await Pagar(serie.Saidas[0].Id, Janeiro9);
        var depois = await SaldoDaConta(Pessoa.Ari, fimDeJaneiro);

        Assert.Equal(400.10m, antes);
        Assert.Equal(antes, depois);
    }

    [Fact]
    public async Task PA12_PagarContaFixaPagaComCofrinho_NaoMudaOSaldoDoCofrinho()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Cofrinho, pessoa: null) with { CofrinhoId = CofrinhoAriDiaADia });
        var saldoUrl = $"/api/cofrinhos/{CofrinhoAriDiaADia}/saldo?data=2027-01-31";

        var antes = (await _client.GetFromJsonAsync<SaldoCofrinhoResponse>(saldoUrl))!.Saldo;
        await Pagar(serie.Saidas[0].Id, Janeiro9);
        var depois = (await _client.GetFromJsonAsync<SaldoCofrinhoResponse>(saldoUrl))!.Saldo;

        Assert.Equal(-99.90m, antes);
        Assert.Equal(antes, depois);
    }

    // ---------- Pagar duas vezes (D-36) ----------

    [Fact]
    public async Task D36_PagarDuasVezes_Devolve200_ComAMesmaDataNadaMuda_EComOutraDataCorrigeAData()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        var id = serie.Saidas[0].Id;
        var primeira = await Pagar(id, Janeiro9);

        Assert.Equal(primeira, await Pagar(id, Janeiro9));

        var corrigida = await Pagar(id, new DateOnly(2027, 1, 8));
        Assert.Equal(primeira with { DataPagamento = new DateOnly(2027, 1, 8) }, corrigida);
        Assert.Equal(corrigida, (await Listar()).Single(s => s.Id == id));
    }

    // ---------- Recusas (D-36) ----------

    [Fact]
    public async Task D36_IdInexistente_Devolve404()
    {
        var response = await PostPagar(999_999, Janeiro9);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(SaidaService.NaoEncontradaMessage, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    [Fact]
    public async Task D36_SemDataDePagamento_Devolve400NoCampo_ENadaMuda()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));

        var response = await _client.PostAsJsonAsync($"{Url}/{serie.Saidas[0].Id}/pagar", new PagarSaidaRequest(null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!;
        Assert.Equal([SaidaService.DataPagamentoObrigatoriaMessage], problem.Errors["dataPagamento"]);
        Assert.Equal(serie.Saidas, await Listar());
    }

    [Fact]
    public async Task D36_SaidaAvulsa_Devolve422_ENadaMuda()
    {
        await GravarConfiguracao(500m, 500m);
        var avulsa = await Criar(new SaidaRequest(Janeiro9, CategoriaCasa, "Presente", 50m, FormaPagamento.Pix, Pessoa.Ari));

        var problem = await AssertRegra(await PostPagar(avulsa.Id, Janeiro9));

        Assert.Equal(Saida.SoContaFixaPodeSerPagaMessage, problem.Detail);
        Assert.Equal([avulsa], await Listar());
    }

    [Fact]
    public async Task D36_ContaFixaNoCredito_Devolve422_PorqueQuemEhPagaEhAFatura()
    {
        var cartao = await GravarCartao(Pessoa.Ari);
        var serie = await CriarSerie(Recorrente(FormaPagamento.Credito, pessoa: null) with { CartaoId = cartao.Id });

        var problem = await AssertRegra(await PostPagar(serie.Saidas[0].Id, Janeiro9));

        Assert.Equal(Saida.ContaNoCreditoPagaPelaFaturaMessage, problem.Detail);
        Assert.Equal(serie.Saidas, await Listar());
    }

    // ---------- Edição depois de paga (D-35, D-36) ----------

    [Fact]
    public async Task D36_EditarContaPaga_MantemASituacaoEADataDePagamento()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        var paga = await Pagar(serie.Saidas[0].Id, Janeiro9);
        var corpo = new SaidaRequest(
            paga.Data, paga.CategoriaId, paga.Descricao, 120m, paga.Forma, paga.Pessoa, Vencimento: paga.Vencimento);

        var response = await _client.PutAsJsonAsync($"{Url}/{paga.Id}", corpo);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var editada = (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
        Assert.Equal(paga with { Valor = 120m }, editada);
    }

    // ---------- Conta paga editada para "A definir" (B-12, D-37) ----------

    [Fact]
    public async Task D37_ContaPagaEditadaParaADefinir_Devolve422ComAMensagemDaB12_ENadaMuda()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        var paga = await Pagar(serie.Saidas[0].Id, Janeiro9);
        var antes = await Listar();

        var response = await _client.PutAsJsonAsync($"{Url}/{paga.Id}", ParaADefinir(paga));

        var problem = await AssertRegra(response);
        Assert.Equal(Saida.DefinaAFormaDePagamentoMessage, problem.Detail);
        Assert.Contains("forma de pagamento", problem.Detail);
        Assert.Equal(antes, await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.Saidas.SingleAsync(s => s.Id == paga.Id);
        Assert.Equal(FormaPagamento.Pix, gravada.FormaPagamento);
        Assert.Equal(SituacaoConta.Paga, gravada.Situacao);
        Assert.Equal(Janeiro9, gravada.DataPagamento);
        var serieGravada = await context.SeriesSaida.SingleAsync(s => s.Id == serie.Id);
        Assert.Equal(FormaPagamento.Pix, serieGravada.Forma);
    }

    [Fact]
    public async Task D37_EstaEProximas_ComUmaOcorrenciaSeguintePaga_Devolve422_ENadaMuda()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        await Pagar(serie.Saidas[1].Id, Janeiro9);
        var antes = await Listar();
        var janeiro = serie.Saidas[0];

        var response = await _client.PutAsJsonAsync($"{Url}/{janeiro.Id}?escopo=esta-e-proximas", ParaADefinir(janeiro));

        var problem = await AssertRegra(response);
        Assert.Equal(Saida.DefinaAFormaDePagamentoMessage, problem.Detail);
        Assert.Equal(antes, await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        var serieGravada = await context.SeriesSaida.SingleAsync(s => s.Id == serie.Id);
        Assert.Equal(FormaPagamento.Pix, serieGravada.Forma);
    }

    [Fact]
    public async Task D37_ContaPendenteEditadaParaADefinir_EhAceita()
    {
        var serie = await CriarSerie(Recorrente(FormaPagamento.Pix, Pessoa.Ari));
        var pendente = serie.Saidas[0];

        var response = await _client.PutAsJsonAsync($"{Url}/{pendente.Id}", ParaADefinir(pendente));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var editada = (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
        Assert.Equal(FormaPagamento.ADefinir, editada.Forma);
        Assert.Null(editada.Pessoa);
        Assert.Equal(SituacaoConta.Pendente, editada.Situacao);
        Assert.Equal(editada, (await Listar()).Single(s => s.Id == pendente.Id));
    }

    // ---------- Auxiliares ----------

    private static SaidaRequest Recorrente(FormaPagamento forma, Pessoa? pessoa) =>
        new(Janeiro1, CategoriaCasa, "Internet", 99.90m, forma, pessoa, Vencimento: new DateOnly(2027, 1, 10),
            Recorrencia: new RecorrenciaRequest("mensal", new DateOnly(2027, 3, 1)));

    private static SaidaRequest ParaADefinir(SaidaResponse saida) =>
        new(saida.Data, saida.CategoriaId, saida.Descricao, saida.Valor, FormaPagamento.ADefinir, null,
            Vencimento: saida.Vencimento);

    private Task<HttpResponseMessage> PostPagar(int id, DateOnly dataPagamento) =>
        _client.PostAsJsonAsync($"{Url}/{id}/pagar", new PagarSaidaRequest(dataPagamento));

    private async Task<SaidaResponse> Pagar(int id, DateOnly dataPagamento)
    {
        var response = await PostPagar(id, dataPagamento);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
    }

    private async Task<SaidaResponse> Criar(SaidaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
    }

    private async Task<SerieSaidaResponse> CriarSerie(SaidaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SerieSaidaResponse>())!;
    }

    private async Task<List<SaidaResponse>> Listar()
    {
        var response = await _client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<SaidaResponse>>())!;
    }

    /// <summary>
    /// Saldo da conta calculado com o que está gravado no banco (D-04, RN-02). Ainda não há endpoint de saldo da conta
    /// (é do painel, T-30); por isso o teste lê os lançamentos gravados e usa o mesmo <see cref="SaldoContaCalculator"/>.
    /// </summary>
    private async Task<decimal> SaldoDaConta(Pessoa pessoa, DateOnly ate)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var configuracao = await context.Configuracoes.SingleAsync();
        return SaldoContaCalculator.Calcular(
            pessoa,
            pessoa == Pessoa.Ari ? configuracao.SaldoInicialContaAri : configuracao.SaldoInicialContaAsafe,
            ate,
            await context.Entradas.AsNoTracking().ToListAsync(),
            await context.Saidas.AsNoTracking().ToListAsync(),
            await context.DepositosCofrinho.AsNoTracking().ToListAsync(),
            await context.Transferencias.AsNoTracking().ToListAsync());
    }

    private async Task GravarConfiguracao(decimal saldoAri, decimal saldoAsafe)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Configuracoes.Add(Configuracao.Criar(2027, saldoAri, saldoAsafe));
        await context.SaveChangesAsync();
    }

    private async Task<Cartao> GravarCartao(Pessoa pessoa)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var cartao = Cartao.Criar($"Cartão {pessoa} {Guid.NewGuid():N}"[..30], pessoa, 3, 10);
        context.Cartoes.Add(cartao);
        await context.SaveChangesAsync();
        return cartao;
    }

    private static async Task<ProblemDetails> AssertRegra(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }
}
