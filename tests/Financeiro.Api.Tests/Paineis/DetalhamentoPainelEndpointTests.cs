using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Tests.Paineis;

/// <summary>
/// T-33: <c>GET /painel/detalhamento</c>, contra o banco <c>financeiro_test</c> (H-13, RN-15, CA-09, D-45).
/// Dados fictícios (C-23): valores esperados calculados à mão e consistência cruzada com o <c>GET /painel</c>.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class DetalhamentoPainelEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;
    private const int CategoriaVeiculos = 2;
    private const int CategoriaLazer = 9;

    private const string Janeiro = "?ano=2027&mes=1";

    private static readonly DateOnly Dia = new(2027, 1, 20);

    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database).EnsureTestDatabase();
        _client = _factory.CreateClient();

        // RN-19: saldo inicial para as saídas por PIX não serem recusadas.
        var configuracao = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2027, 5000m, 5000m));
        Assert.Equal(HttpStatusCode.OK, configuracao.StatusCode);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    /// <summary>CA-09: duas saídas "Mecânica carro" em Veículos, de 612,50 e 176,00, viram um item de 788,50.</summary>
    [Fact]
    public async Task CA09_FiltroVeiculosEmJaneiro_MostraMecanicaCarroDe788e50()
    {
        await LancarPix("Mecânica carro", 612.50m);
        await LancarPix("Mecânica carro", 176m);
        await LancarPix("Mercado", 300m, CategoriaCasa);
        await LancarPix("Mecânica carro", 90m, data: new DateOnly(2027, 2, 1));

        var item = Assert.Single(await Detalhar($"{Janeiro}&categoriaId={CategoriaVeiculos}"));

        // Item único: 100% do total filtrado.
        Assert.Equal(
            new ItemDoDetalhamentoResponse("Mecânica carro", CategoriaVeiculos, "Veículos", 788.50m, 1m, null), item);
    }

    [Fact]
    public async Task RN15_Com16Itens_Agrupa2EmDemaisItens_ESomaIgualAoPainel()
    {
        for (var i = 1; i <= 16; i++)
        {
            await LancarPix($"Item {i:00}", i + 0.10m);
        }

        var itens = await Detalhar(Janeiro);

        Assert.Equal(15, itens.Count);
        Assert.Equal(Enumerable.Range(3, 14).Reverse().Select(i => $"Item {i:00}"), itens.Take(14).Select(i => i.Descricao));
        Assert.Equal(
            new ItemDoDetalhamentoResponse("Demais itens", null, null, 3.20m, 3.20m / 137.60m, 2), itens[^1]);
        Assert.Equal((await ObterPainel(Janeiro)).Saidas, itens.Sum(i => i.Valor));

        // RN-15: com a categoria filtrada, vêm todos.
        Assert.Equal(16, (await Detalhar($"{Janeiro}&categoriaId={CategoriaVeiculos}")).Count);
    }

    /// <summary>D-45: a soma dos itens é o Total de saídas do <c>GET /painel</c> com os mesmos parâmetros.</summary>
    [Fact]
    public async Task RN15_SomaDosItens_IgualAoTotalDeSaidasDoPainel_ComESemFiltros()
    {
        var cartao = await LancarCenario();
        (string Query, decimal Total)[] casos =
        [
            ("?ano=2027", 1260m),
            (Janeiro, 1210m),
            ("?ano=2027&mes=2", 50m),
            ($"{Janeiro}&pessoa={(int)Pessoa.Ari}", 210m), // PIX 100 + crédito 80 + compartilhado 30
            ($"{Janeiro}&pessoa={(int)Pessoa.Asafe}", 400m),
            ($"{Janeiro}&categoriaId={CategoriaVeiculos}", 180m),
            ($"{Janeiro}&forma={(int)FormaPagamento.ADefinir}", 600m),
            ($"{Janeiro}&cartaoId={cartao}", 80m),
            ($"{Janeiro}&pessoa={(int)Pessoa.Ari}&categoriaId={CategoriaVeiculos}&forma={(int)FormaPagamento.Pix}", 100m),
        ];

        foreach (var (query, total) in casos)
        {
            var itens = await Detalhar(query);

            Assert.Equal(total, itens.Sum(i => i.Valor));
            Assert.Equal((await ObterPainel(query)).Saidas, itens.Sum(i => i.Valor));
            Assert.Equal(1d, (double)itens.Sum(i => i.Percentual), precision: 12);
        }
    }

    [Fact]
    public async Task RN15_SemSaidasNoPeriodoOuNoFiltro_DevolveListaVazia()
    {
        await LancarPix("Mercado", 10m);

        Assert.Empty(await Detalhar("?ano=2027&mes=2"));
        Assert.Empty(await Detalhar($"{Janeiro}&categoriaId=999999"));
        Assert.Empty(await Detalhar($"{Janeiro}&cartaoId=999999"));
    }

    [Theory]
    [InlineData("", "ano")]
    [InlineData("?ano=1", "ano")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=2027&pessoa=99", "pessoa")]
    [InlineData("?ano=2027&forma=99", "forma")]
    public async Task RN15_ParametroInvalido_Retorna400ComOCampo(string query, string campo)
    {
        var response = await _client.GetAsync($"/api/painel/detalhamento{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([campo], problem!.Errors.Keys);
    }

    /// <summary>
    /// Janeiro: PIX de 100 (Ari) e crédito de 80 (cartão da Ari) em Veículos; PIX de 400 (Asafe) em Casa; 600 a definir, sem
    /// responsável; e 30 pagos pela Ari com o Compartilhado. Fevereiro: PIX de 50. Devolve o id do cartão.
    /// </summary>
    private async Task<int> LancarCenario()
    {
        var compartilhado = (await Lancar<CriarCofrinhoRequest, CofrinhoResponse>("/api/cofrinhos",
            new CriarCofrinhoRequest("Teste casal", TitularCofrinho.Compartilhado, null, 300m, 0m))).Id;
        var cartao = (await Lancar<CriarCartaoRequest, CartaoResponse>("/api/cartoes",
            new CriarCartaoRequest("Teste Ari", Pessoa.Ari, 10, 17))).Id;

        await LancarPix("Combustível", 100m);
        await LancarSaida(new SaidaRequest(
            Dia, CategoriaVeiculos, "Bateria", 80m, FormaPagamento.Credito, CartaoId: cartao));
        await LancarSaida(new SaidaRequest(Dia, CategoriaCasa, "Mercado", 400m, FormaPagamento.Pix, Pessoa.Asafe));
        await LancarSaida(new SaidaRequest(Dia, CategoriaCasa, "Reforma", 600m, FormaPagamento.ADefinir));
        await LancarSaida(new SaidaRequest(
            Dia, CategoriaLazer, "Cinema", 30m, FormaPagamento.Cofrinho, CofrinhoId: compartilhado, PessoaCofrinho: Pessoa.Ari));
        await LancarPix("Combustível", 50m, data: new DateOnly(2027, 2, 5));
        return cartao;
    }

    private Task LancarPix(string descricao, decimal valor, int categoriaId = CategoriaVeiculos, DateOnly? data = null) =>
        LancarSaida(new SaidaRequest(data ?? Dia, categoriaId, descricao, valor, FormaPagamento.Pix, Pessoa.Ari));

    private async Task LancarSaida(SaidaRequest saida)
    {
        var response = await _client.PostAsJsonAsync("/api/saidas", saida);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<TResposta> Lancar<T, TResposta>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TResposta>())!;
    }

    private async Task<List<ItemDoDetalhamentoResponse>> Detalhar(string query) =>
        await Obter<List<ItemDoDetalhamentoResponse>>($"/api/painel/detalhamento{query}");

    private Task<PainelResponse> ObterPainel(string query) => Obter<PainelResponse>($"/api/painel{query}");

    private async Task<T> Obter<T>(string rota)
    {
        var response = await _client.GetAsync(rota);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
