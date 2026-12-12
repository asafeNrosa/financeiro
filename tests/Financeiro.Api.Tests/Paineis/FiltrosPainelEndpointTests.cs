using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Entradas;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Tests.Paineis;

/// <summary>
/// T-31: filtros de responsável, categoria, forma e cartão no <c>GET /painel</c>, contra o banco <c>financeiro_test</c>
/// (RF-16, RN-01, RN-16, CA-04, CA-14, CA-29, D-43). Dados fictícios (C-23), com valores esperados calculados à mão.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class FiltrosPainelEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaVeiculos = 2;
    private const int CategoriaFinanciamento = 3;
    private const int CategoriaRenegociacoes = 4;
    private const int CategoriaLazer = 9;

    private const string Marco = "?ano=2027&mes=3";

    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;
    private int _cartaoAri;
    private int _cartaoAsafe;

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

    /// <summary>CA-04: saída "A definir" não aparece para Ari nem para Asafe, só em "Ambos" (sem o filtro).</summary>
    [Fact]
    public async Task CA04_SaidaADefinir_SoApareceEmAmbos()
    {
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 4, 10), CategoriaFinanciamento, "Moto", 588.56m, FormaPagamento.ADefinir));

        // No mês dela, pelo Total de saídas; na posição do mês anterior, também pelo Comprometido.
        const string query = "?ano=2027&mes=4&posicao=3";
        var ambos = await Obter(query);
        var ari = await Obter($"{query}&pessoa={(int)Pessoa.Ari}");
        var asafe = await Obter($"{query}&pessoa={(int)Pessoa.Asafe}");

        Assert.Equal((588.56m, 588.56m), (ambos.Saidas, ambos.Comprometido));
        Assert.Equal((0m, 0m), (ari.Saidas, ari.Comprometido));
        Assert.Equal((0m, 0m), (asafe.Saidas, asafe.Comprometido));
    }

    /// <summary>CA-14: o filtro de categoria "Veículos" não muda Disponível nem Reservado.</summary>
    [Fact]
    public async Task CA14_FiltroDeCategoriaVeiculos_NaoMudaDisponivelNemReservado()
    {
        await LancarCenario();
        var semFiltro = await Obter(Marco);

        var veiculos = await Obter($"{Marco}&categoriaId={CategoriaVeiculos}");

        // Comprometido: a fatura de abril (80, Veículos); saídas: PIX de 100 e a compra de 80.
        Assert.Equal(ComFiltroDeSaida(semFiltro, comprometido: 80m, saidas: 180m), veiculos);
        Assert.NotEqual(semFiltro.Comprometido, veiculos.Comprometido);
    }

    /// <summary>CA-29: o filtro de Boleto não muda os saldos, e o Comprometido considera só as dívidas no boleto.</summary>
    [Fact]
    public async Task CA29_FiltroDeFormaBoleto_NaoMudaSaldos_EFiltraOComprometido()
    {
        await LancarCenario();
        var semFiltro = await Obter(Marco);

        var boleto = await Obter($"{Marco}&forma={(int)FormaPagamento.BoletoDebitoAuto}");

        Assert.Equal(ComFiltroDeSaida(semFiltro, comprometido: 600m, saidas: 300m), boleto);
    }

    /// <summary>Base dos demais testes: os valores sem filtro no fim de março.</summary>
    [Fact]
    public async Task RF16_SemFiltro_MostraOCasal()
    {
        await LancarCenario();

        Assert.Equal(new PainelResponse(
            Disponivel: 3900m, // 1.000 + 500 + 1.500 + 1.000 − 100
            Reservado: 470m, // 200 + 300 − 30
            Comprometido: 950m, // boleto 2 × 300, faturas 80 + 120, acordo 150
            Patrimonio: 4370m,
            SaldoLivre: 2950m,
            Entradas: 2500m,
            Saidas: 630m), await Obter(Marco)); // 100 + 300 + 80 + 120 + 30
    }

    /// <summary>RN-01, RN-16, RN-20 e D-23: o responsável muda os 7 indicadores.</summary>
    [Fact]
    public async Task RN16_FiltroDeResponsavel_MudaOsSeteIndicadores()
    {
        await LancarCenario();

        Assert.Equal(new PainelResponse(
            Disponivel: 2400m,
            Reservado: 200m,
            Comprometido: 80m,
            Patrimonio: 2600m,
            SaldoLivre: 2320m,
            Entradas: 1500m,
            Saidas: 210m), await Obter($"{Marco}&pessoa={(int)Pessoa.Ari}")); // PIX 100 + crédito 80 + compartilhado 30
        Assert.Equal(new PainelResponse(
            Disponivel: 1500m,
            Reservado: 0m, // o Compartilhado só aparece em "Ambos"
            Comprometido: 270m,
            Patrimonio: 1500m,
            SaldoLivre: 1230m,
            Entradas: 1000m,
            Saidas: 120m), await Obter($"{Marco}&pessoa={(int)Pessoa.Asafe}"));
    }

    [Fact]
    public async Task RN16_FiltroDeCartao_DeixaSoAsComprasDele()
    {
        await LancarCenario();
        var semFiltro = await Obter(Marco);

        Assert.Equal(ComFiltroDeSaida(semFiltro, 80m, 80m), await Obter($"{Marco}&cartaoId={_cartaoAri}"));
        Assert.Equal(ComFiltroDeSaida(semFiltro, 120m, 120m), await Obter($"{Marco}&cartaoId={_cartaoAsafe}"));
    }

    [Fact]
    public async Task RN16_FiltrosJuntos_ValemPorIntersecao()
    {
        await LancarCenario();
        var ari = await Obter($"{Marco}&pessoa={(int)Pessoa.Ari}");

        var filtrado = await Obter(
            $"{Marco}&pessoa={(int)Pessoa.Ari}&categoriaId={CategoriaVeiculos}" +
            $"&forma={(int)FormaPagamento.Credito}&cartaoId={_cartaoAri}");

        Assert.Equal(ComFiltroDeSaida(ari, 80m, 80m), filtrado);
    }

    /// <summary>B-08 e D-43: sem lançamentos no filtro, só o Comprometido e as saídas zeram; não há erro.</summary>
    [Fact]
    public async Task B08_FiltroSemLancamentos_ZeraComprometidoESaidas_SemErro()
    {
        await LancarCenario();
        var zerado = ComFiltroDeSaida(await Obter(Marco), 0m, 0m);

        Assert.Equal(zerado, await Obter($"{Marco}&categoriaId=999999"));
        Assert.Equal(zerado, await Obter($"{Marco}&cartaoId=999999"));
        Assert.Equal(zerado, await Obter($"{Marco}&cartaoId={_cartaoAri}&forma={(int)FormaPagamento.Pix}"));
    }

    [Theory]
    [InlineData("&pessoa=99", "pessoa")]
    [InlineData("&forma=99", "forma")]
    public async Task RF16_FiltroForaDoEnum_Retorna400ComOCampo(string filtro, string campo)
    {
        var response = await _client.GetAsync($"/api/painel{Marco}{filtro}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([campo], problem!.Errors.Keys);
    }

    /// <summary>RN-16: Disponível, Reservado, Patrimônio e entradas iguais; o Saldo livre acompanha o Comprometido.</summary>
    private static PainelResponse ComFiltroDeSaida(PainelResponse semFiltro, decimal comprometido, decimal saidas) =>
        semFiltro with
        {
            Comprometido = comprometido,
            SaldoLivre = semFiltro.Disponivel - comprometido,
            Saidas = saidas,
        };

    /// <summary>
    /// Saldos iniciais: Ari 1.000, Asafe 500, cofrinho da Ari 200 e Compartilhado 300. Em março: entradas de 1.500 (Ari) e
    /// 1.000 (Asafe); PIX de 100 da Ari em Veículos; financiamento no boleto de 300, de março a maio; crédito da Ari de 80
    /// em Veículos e do Asafe de 120 em Lazer, com faturas em abril; e 30 pagos pela Ari com o Compartilhado.
    /// Em abril, acordo de 150 por PIX do Asafe.
    /// </summary>
    private async Task LancarCenario()
    {
        var configuracao = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2027, 1000m, 500m));
        Assert.Equal(HttpStatusCode.OK, configuracao.StatusCode);
        await Lancar("/api/cofrinhos", new CriarCofrinhoRequest("Teste Ari", TitularCofrinho.Ari, null, 200m, 0m));
        var compartilhado = (await Lancar<CriarCofrinhoRequest, CofrinhoResponse>("/api/cofrinhos",
            new CriarCofrinhoRequest("Teste casal", TitularCofrinho.Compartilhado, null, 300m, 0m))).Id;
        _cartaoAri = (await Lancar<CriarCartaoRequest, CartaoResponse>("/api/cartoes",
            new CriarCartaoRequest("Teste Ari", Pessoa.Ari, 10, 17))).Id;
        _cartaoAsafe = (await Lancar<CriarCartaoRequest, CartaoResponse>("/api/cartoes",
            new CriarCartaoRequest("Teste Asafe", Pessoa.Asafe, 10, 17))).Id;

        var dia = new DateOnly(2027, 3, 20); // depois do fechamento: fatura de abril
        await Lancar("/api/entradas", new EntradaRequest(dia, TipoEntrada.SalarioFixo, 1500m, Pessoa.Ari, null));
        await Lancar("/api/entradas", new EntradaRequest(dia, TipoEntrada.SalarioFixo, 1000m, Pessoa.Asafe, null));
        await Lancar("/api/saidas", new SaidaRequest(dia, CategoriaVeiculos, "Combustível", 100m, FormaPagamento.Pix, Pessoa.Ari));
        await Lancar("/api/saidas", new SaidaRequest(
            dia, CategoriaFinanciamento, "Moto", 300m, FormaPagamento.BoletoDebitoAuto, Vencimento: dia, Parcelas: 3));
        await Lancar("/api/saidas", new SaidaRequest(
            dia, CategoriaVeiculos, "Bateria", 80m, FormaPagamento.Credito, CartaoId: _cartaoAri));
        await Lancar("/api/saidas", new SaidaRequest(
            dia, CategoriaLazer, "Passeio", 120m, FormaPagamento.Credito, CartaoId: _cartaoAsafe));
        await Lancar("/api/saidas", new SaidaRequest(
            dia, CategoriaLazer, "Cinema", 30m, FormaPagamento.Cofrinho, CofrinhoId: compartilhado, PessoaCofrinho: Pessoa.Ari));
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 4, 5), CategoriaRenegociacoes, "Acordo", 150m, FormaPagamento.Pix, Pessoa.Asafe));
    }

    private async Task<HttpResponseMessage> Lancar<T>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return response;
    }

    private async Task<TResposta> Lancar<T, TResposta>(string rota, T corpo) =>
        (await (await Lancar(rota, corpo)).Content.ReadFromJsonAsync<TResposta>())!;

    private async Task<PainelResponse> Obter(string query)
    {
        var response = await _client.GetAsync($"/api/painel{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PainelResponse>())!;
    }
}
