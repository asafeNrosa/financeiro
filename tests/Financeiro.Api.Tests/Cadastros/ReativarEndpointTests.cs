using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Categorias;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Depositos;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Tests.Cadastros;

/// <summary>
/// T-49b: reativar categoria e cofrinho contra o banco <c>financeiro_test</c> (RF-01, RF-03, B-04, B-05, CA-30, D-67).
/// Os dados são fictícios (C-23) e lançados pela API.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class ReativarEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;
    private const int CategoriaLazer = 9;

    private static readonly DateOnly Marco10 = new(2027, 3, 10);

    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database).EnsureTestDatabase();
        _client = _factory.CreateClient();
        var response = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2027, 1000m, 500m));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task CA30_CategoriaReativada_VoltaAListaDeNovosLancamentos_EEhAceitaNumaSaida()
    {
        var saida = new SaidaRequest(Marco10, CategoriaLazer, "Cinema", 40m, FormaPagamento.Pix, Pessoa.Ari);
        await Postar($"/api/categorias/{CategoriaLazer}/desativar", HttpStatusCode.NoContent);
        Assert.DoesNotContain(await CategoriasAtivas(), c => c.Id == CategoriaLazer);
        await AssertRecusado("/api/saidas", saida, SaidaService.CategoriaDesativadaMessage);

        await Postar($"/api/categorias/{CategoriaLazer}/reativar", HttpStatusCode.NoContent);

        Assert.Contains(new CategoriaResponse(CategoriaLazer, "Lazer", true), await CategoriasAtivas());
        await Lancar("/api/saidas", saida);
    }

    [Fact]
    public async Task CA30_CofrinhoReativado_VoltaAtivo_EAceitaDepositoESaida()
    {
        var cofrinho = await CriarCofrinho(100m);
        var rotaDeposito = $"/api/cofrinhos/{cofrinho.Id}/depositos";
        var deposito = new DepositoRequest(Marco10, 30m, Pessoa.Ari);
        var saida = new SaidaRequest(
            Marco10, CategoriaCasa, "Presente", 20m, FormaPagamento.Cofrinho, CofrinhoId: cofrinho.Id);
        await Postar($"/api/cofrinhos/{cofrinho.Id}/desativar", HttpStatusCode.NoContent);
        Assert.Contains(cofrinho with { Ativo = false }, await Cofrinhos());
        await AssertRecusado(rotaDeposito, deposito, DepositoService.CofrinhoDesativadoMessage);
        await AssertRecusado("/api/saidas", saida, SaidaService.CofrinhoDesativadoMessage);

        await Postar($"/api/cofrinhos/{cofrinho.Id}/reativar", HttpStatusCode.NoContent);

        Assert.Contains(cofrinho, await Cofrinhos());
        await Lancar(rotaDeposito, deposito);
        await Lancar("/api/saidas", saida);
        var saldo = await _client.GetFromJsonAsync<SaldoCofrinhoResponse>(
            $"/api/cofrinhos/{cofrinho.Id}/saldo?data=2027-12-31");
        Assert.Equal(110m, saldo!.Saldo);
    }

    /// <summary>
    /// CA-30: cofrinho com saldo 100 + 300 − 40 = 360; Ari 1.000 − 300 − 60 = 640 e Asafe 500. Os 7 valores do painel e
    /// os lançamentos são os mesmos antes de desativar, com o cofrinho e a categoria desativados e depois de reativar.
    /// </summary>
    [Fact]
    public async Task CA30_DesativarEReativar_NaoMudaOPainelNemOsLancamentos()
    {
        var cofrinho = await CriarCofrinho(100m);
        await Lancar($"/api/cofrinhos/{cofrinho.Id}/depositos", new DepositoRequest(Marco10, 300m, Pessoa.Ari));
        await Lancar("/api/saidas", new SaidaRequest(
            Marco10, CategoriaLazer, "Cinema", 40m, FormaPagamento.Cofrinho, CofrinhoId: cofrinho.Id));
        await Lancar("/api/saidas", new SaidaRequest(Marco10, CategoriaLazer, "Parque", 60m, FormaPagamento.Pix, Pessoa.Ari));
        var painel = await Painel();
        var lancamentos = await Lancamentos();
        Assert.Equal((1140m, 360m, 1500m), (painel.Disponivel, painel.Reservado, painel.Patrimonio));

        foreach (var acao in new[] { "desativar", "reativar" })
        {
            await Postar($"/api/cofrinhos/{cofrinho.Id}/{acao}", HttpStatusCode.NoContent);
            await Postar($"/api/categorias/{CategoriaLazer}/{acao}", HttpStatusCode.NoContent);

            Assert.Equal(painel, await Painel());
            Assert.Equal(lancamentos, await Lancamentos());
        }
    }

    [Theory]
    [InlineData("categorias")]
    [InlineData("cofrinhos")]
    public async Task CA30_ReativarDuasVezes_OuOQueJaEstaAtivo_Devolve204ENaoMudaNada(string recurso)
    {
        var antes = await _client.GetStringAsync($"/api/{recurso}");

        await Postar($"/api/{recurso}/2/reativar", HttpStatusCode.NoContent);
        Assert.Equal(antes, await _client.GetStringAsync($"/api/{recurso}"));

        await Postar($"/api/{recurso}/2/desativar", HttpStatusCode.NoContent);
        Assert.NotEqual(antes, await _client.GetStringAsync($"/api/{recurso}"));
        await Postar($"/api/{recurso}/2/reativar", HttpStatusCode.NoContent);
        await Postar($"/api/{recurso}/2/reativar", HttpStatusCode.NoContent);
        Assert.Equal(antes, await _client.GetStringAsync($"/api/{recurso}"));
    }

    [Theory]
    [InlineData("categorias", "Categoria não encontrada.")]
    [InlineData("cofrinhos", CofrinhoService.NaoEncontradoMessage)]
    public async Task T49B_ReativarInexistente_Devolve404(string recurso, string mensagem)
    {
        var response = await Postar($"/api/{recurso}/999999/reativar", HttpStatusCode.NotFound);

        Assert.Equal(mensagem, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    /// <summary>D-67: o nome de um item desativado continua único, então reativar nunca encontra outro com o mesmo nome.</summary>
    [Fact]
    public async Task T49B_NomeDeItemDesativado_ContinuaRecusado_EReativarDevolveOItemComONome()
    {
        var cofrinho = await CriarCofrinho(0m);
        await Postar($"/api/cofrinhos/{cofrinho.Id}/desativar", HttpStatusCode.NoContent);
        await Postar($"/api/categorias/{CategoriaLazer}/desativar", HttpStatusCode.NoContent);

        await AssertRecusado(
            "/api/cofrinhos", new CriarCofrinhoRequest(cofrinho.Nome, TitularCofrinho.Ari, null, 0m, 0m),
            CofrinhoService.NomeRepetidoMessage);
        await AssertRecusado("/api/categorias", new CategoriaRequest("Lazer"), CategoriaService.NomeRepetidoMessage);

        await Postar($"/api/cofrinhos/{cofrinho.Id}/reativar", HttpStatusCode.NoContent);
        await Postar($"/api/categorias/{CategoriaLazer}/reativar", HttpStatusCode.NoContent);
        Assert.Contains(cofrinho, await Cofrinhos());
        Assert.Contains(new CategoriaResponse(CategoriaLazer, "Lazer", true), await CategoriasAtivas());
    }

    private async Task<HttpResponseMessage> Postar(string rota, HttpStatusCode esperado)
    {
        var response = await _client.PostAsync(rota, null);
        Assert.Equal(esperado, response.StatusCode);
        return response;
    }

    private async Task<HttpResponseMessage> Lancar<T>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return response;
    }

    private async Task AssertRecusado<T>(string rota, T corpo, string mensagem)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(mensagem, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    private async Task<CofrinhoResponse> CriarCofrinho(decimal saldoInicial)
    {
        var response = await Lancar(
            "/api/cofrinhos", new CriarCofrinhoRequest("Viagem", TitularCofrinho.Ari, "Praia", saldoInicial, 500m));
        return (await response.Content.ReadFromJsonAsync<CofrinhoResponse>())!;
    }

    private async Task<List<CategoriaResponse>> CategoriasAtivas() =>
        (await _client.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias?ativas=true"))!;

    private async Task<List<CofrinhoResponse>> Cofrinhos() =>
        (await _client.GetFromJsonAsync<List<CofrinhoResponse>>("/api/cofrinhos"))!;

    private async Task<PainelResponse> Painel() =>
        (await _client.GetFromJsonAsync<PainelResponse>("/api/painel?ano=2027&mes=3"))!;

    /// <summary>Saídas e depósitos de março, como a API devolve.</summary>
    private async Task<string> Lancamentos() =>
        await _client.GetStringAsync("/api/saidas?ano=2027&mes=3") +
        await _client.GetStringAsync("/api/depositos?ano=2027&mes=3");
}
