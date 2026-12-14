using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Categorias;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Depositos;
using Financeiro.Application.Entradas;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Application.Transferencias;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Paineis;

/// <summary>
/// T-30: os 7 indicadores do <c>GET /painel</c> contra o banco <c>financeiro_test</c> (RF-15, RF-16, D-15, D-42).
/// Os dados são fictícios (C-23) e lançados pela API; os valores esperados foram calculados à mão.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class PainelEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;
    private const int CategoriaFinanciamento = 3;
    private const int CategoriaRenegociacoes = 4;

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

    /// <summary>
    /// Critério da T-30. Fim de março de 2027 (<see cref="LancarCenario"/>):
    /// Ari = 1.000 + 3.000 − 200 (PIX) − 300 (depósito) + 100 (transferência) = 3.600;
    /// Asafe = 500 + 2.000 − 100 = 2.400; Disponível = 6.000.
    /// Reservado = 50 + 300 − 40 = 310. Comprometido = moto, abril a setembro (6 × 588,56 = 3.531,36) + fatura de abril (150).
    /// </summary>
    [Fact]
    public async Task RF15_FimDeMarco_DevolveOs7ValoresConhecidos()
    {
        await LancarCenario();

        var painel = await Obter("?ano=2027&mes=3");

        Assert.Equal(6000m, painel.Disponivel);
        Assert.Equal(310m, painel.Reservado);
        Assert.Equal(3681.36m, painel.Comprometido);
        Assert.Equal(6310m, painel.Patrimonio);
        Assert.Equal(2318.64m, painel.SaldoLivre);
        Assert.Equal(2000m, painel.Entradas); // só a de março
        Assert.Equal(778.56m, painel.Saidas); // moto 588,56 + cofrinho 40 + crédito 150, no mês da compra
    }

    [Fact]
    public async Task RF15_JsonTemExatamenteOs7CamposDoContrato()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/api/painel?ano=2027");

        Assert.Equal(
            ["disponivel", "reservado", "comprometido", "patrimonio", "saldoLivre", "entradas", "saidas"],
            json.EnumerateObject().Select(p => p.Name));
    }

    /// <summary>D-42: sem mês e sem posição, totais do ano inteiro e saldos no fim de dezembro (fatura de abril já descontada).</summary>
    [Fact]
    public async Task RF16_SoComOAno_TotaisDoAnoESaldosNoFimDeDezembro()
    {
        await LancarCenario();

        var painel = await Obter("?ano=2027");

        Assert.Equal(new PainelResponse(
            Disponivel: 5850m,
            Reservado: 310m,
            Comprometido: 0m,
            Patrimonio: 6160m,
            SaldoLivre: 5850m,
            Entradas: 5000m,
            Saidas: 5687.04m), painel); // 9 × 588,56 + 200 + 40 + 150
        Assert.Equal(painel, await Obter("?ano=2027&posicao=12"));
    }

    /// <summary>D-22 e D-42: "início do ano" só tem os saldos iniciais, e janeiro já é comprometido.</summary>
    [Fact]
    public async Task RF16_PosicaoInicioDoAno_MostraSaldosIniciaisETodoOAnoComprometido()
    {
        await LancarCenario();

        var painel = await Obter("?ano=2027&posicao=inicio");

        Assert.Equal(1500m, painel.Disponivel);
        Assert.Equal(50m, painel.Reservado);
        Assert.Equal(5447.04m, painel.Comprometido); // 9 × 588,56 + 150
        Assert.Equal(1550m, painel.Patrimonio);
        Assert.Equal(-3947.04m, painel.SaldoLivre);
        Assert.Equal(5000m, painel.Entradas);
        Assert.Equal(5687.04m, painel.Saidas);
    }

    /// <summary>D-42: a posição muda os saldos e o Comprometido; o mês, só os totais.</summary>
    [Fact]
    public async Task RF16_PosicaoEMesSaoIndependentes()
    {
        await LancarCenario();

        var marco = await Obter("?ano=2027&mes=3");
        var janeiroNaPosicaoDeMarco = await Obter("?ano=2027&mes=1&posicao=3");

        Assert.Equal(marco with { Entradas = 3000m, Saidas = 588.56m }, janeiroNaPosicaoDeMarco);
    }

    /// <summary>CA-23: com a conta da Ari zerada, a compra no crédito é aceita e a fatura dela (vence em 17/04) fica comprometida.</summary>
    [Fact]
    public async Task CA23_ContaDaAriCom0_CompraDe80NoCredito_EhAceita_EAFaturaApareceNoComprometido()
    {
        await Configurar(0m, 0m);
        var cartaoResponse = await Lancar("/api/cartoes", new CriarCartaoRequest("Cartão teste", Pessoa.Ari, 10, 17));
        var cartao = (await cartaoResponse.Content.ReadFromJsonAsync<CartaoResponse>())!.Id;
        Assert.Equal(0m, (await Obter("?ano=2027&mes=3")).Comprometido);

        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 3, 20), CategoriaCasa, "Farmácia", 80m, FormaPagamento.Credito, CartaoId: cartao));

        var painel = await Obter("?ano=2027&mes=3");
        Assert.Equal((0m, 80m), (painel.Disponivel, painel.Comprometido));
    }

    /// <summary>RN-11, D-05 e C-28: o saldo acumula e as parcelas do ano seguinte continuam comprometidas.</summary>
    [Fact]
    public async Task RN11_ParcelasNoAnoSeguinte_EntramNoComprometido_EOSaldoAcumula()
    {
        await Configurar(1000m, 0m);
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 11, 10), CategoriaRenegociacoes, "Acordo", 100m, FormaPagamento.Pix, Pessoa.Ari,
            Vencimento: new DateOnly(2027, 11, 10), Parcelas: 4));

        var fimDe2027 = await Obter("?ano=2027");
        var inicioDe2028 = await Obter("?ano=2028&posicao=inicio");
        var fevereiroDe2028 = await Obter("?ano=2028&mes=2");

        Assert.Equal((800m, 200m, 600m, 200m), (fimDe2027.Disponivel, fimDe2027.Comprometido, fimDe2027.SaldoLivre, fimDe2027.Saidas));
        Assert.Equal((800m, 200m), (inicioDe2028.Disponivel, inicioDe2028.Comprometido));
        Assert.Equal((600m, 0m, 100m), (fevereiroDe2028.Disponivel, fevereiroDe2028.Comprometido, fevereiroDe2028.Saidas));
    }

    /// <summary>D-42: a dívida é reconhecida pelo id da carga inicial, então renomear a categoria não muda o Comprometido.</summary>
    [Fact]
    public async Task RN11_RenomearACategoriaDeDivida_NaoMudaOComprometido()
    {
        await LancarCenario();
        var antes = await Obter("?ano=2027&mes=3");

        var response = await _client.PutAsJsonAsync($"/api/categorias/{CategoriaFinanciamento}", new CategoriaRequest("Moto"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(antes, await Obter("?ano=2027&mes=3"));
    }

    /// <summary>D-25 e D-42: os ids de dívida do Domínio são mesmo Financiamento e Renegociações na carga da migration.</summary>
    [Fact]
    public async Task RN11_IdsDeDivida_SaoFinanciamentoERenegociacoes()
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var ids = Categoria.IdsDeDivida.ToList();

        var nomes = await context.Categorias.Where(c => ids.Contains(c.Id)).OrderBy(c => c.Id).Select(c => c.Nome).ToListAsync();

        Assert.Equal(["Financiamento", "Renegociações"], nomes);
    }

    /// <summary>D-23: cofrinho desativado continua somando no Reservado.</summary>
    [Fact]
    public async Task RN10_CofrinhoDesativado_ContinuaNoReservado()
    {
        var cofrinho = await CriarCofrinho(75m);
        var response = await _client.PostAsync($"/api/cofrinhos/{cofrinho}/desativar", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(75m, (await Obter("?ano=2027")).Reservado);
    }

    [Fact]
    public async Task B08_SemConfiguracaoESemLancamentos_DevolveTudoZerado() =>
        Assert.Equal(new PainelResponse(0m, 0m, 0m, 0m, 0m, 0m, 0m), await Obter("?ano=2027&mes=2"));

    [Theory]
    [InlineData("", "ano")]
    [InlineData("?mes=3", "ano")]
    [InlineData("?ano=1", "ano")]
    [InlineData("?ano=9999", "ano")]
    [InlineData("?ano=2027&mes=0", "mes")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=2027&posicao=0", "posicao")]
    [InlineData("?ano=2027&posicao=13", "posicao")]
    [InlineData("?ano=2027&posicao=fim", "posicao")]
    [InlineData("?ano=2027&posicao=", "posicao")]
    public async Task RF16_ParametroInvalido_Retorna400ComOCampo(string query, string campo)
    {
        var response = await _client.GetAsync($"/api/painel{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([campo], problem!.Errors.Keys);
    }

    /// <summary>D-42: nos limites do calendário aceitos, o painel responde sem erro.</summary>
    [Theory]
    [InlineData("?ano=2&posicao=inicio")]
    [InlineData("?ano=9998&posicao=12")]
    public async Task RF16_AnosLimite_SaoAceitos(string query) => await Obter(query);

    /// <summary>
    /// Saldos iniciais: Ari 1.000, Asafe 500, cofrinho da Ari 50. Financiamento da moto em 9 parcelas de 588,56 no boleto
    /// (janeiro a setembro); entradas de 3.000 (Ari, janeiro) e 2.000 (Asafe, março); em fevereiro, PIX de 200 da Ari,
    /// depósito de 300 dela no cofrinho e transferência de 100 do Asafe para ela; em março, 40 pagos com o cofrinho e
    /// 150 no crédito da Ari depois do fechamento (fatura que vence em 17/04).
    /// </summary>
    private async Task LancarCenario()
    {
        await Configurar(1000m, 500m);
        var cofrinho = await CriarCofrinho(50m);
        var cartaoResponse = await Lancar("/api/cartoes", new CriarCartaoRequest("Cartão teste", Pessoa.Ari, 10, 17));
        var cartao = (await cartaoResponse.Content.ReadFromJsonAsync<CartaoResponse>())!.Id;

        await Lancar("/api/entradas", new EntradaRequest(new DateOnly(2027, 1, 5), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari, null));
        await Lancar("/api/entradas", new EntradaRequest(new DateOnly(2027, 3, 31), TipoEntrada.SalarioFixo, 2000m, Pessoa.Asafe, null));
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 1, 10), CategoriaFinanciamento, "Moto", 588.56m, FormaPagamento.BoletoDebitoAuto,
            Vencimento: new DateOnly(2027, 1, 10), Parcelas: 9));
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 2, 10), CategoriaCasa, "Mercado", 200m, FormaPagamento.Pix, Pessoa.Ari));
        await Lancar($"/api/cofrinhos/{cofrinho}/depositos", new DepositoRequest(new DateOnly(2027, 2, 15), 300m, Pessoa.Ari));
        await Lancar("/api/transferencias", new TransferenciaRequest(
            new DateOnly(2027, 2, 20), 100m, "Ajuste", Pessoa.Asafe, Pessoa.Ari));
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 3, 5), CategoriaCasa, "Presente", 40m, FormaPagamento.Cofrinho, CofrinhoId: cofrinho));
        await Lancar("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 3, 20), CategoriaCasa, "Compra", 150m, FormaPagamento.Credito, CartaoId: cartao));
    }

    private async Task Configurar(decimal saldoAri, decimal saldoAsafe)
    {
        var response = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2027, saldoAri, saldoAsafe));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<int> CriarCofrinho(decimal saldoInicial)
    {
        var response = await Lancar("/api/cofrinhos", new CriarCofrinhoRequest(
            "Cofrinho teste", TitularCofrinho.Ari, null, saldoInicial, 0m));
        return (await response.Content.ReadFromJsonAsync<CofrinhoResponse>())!.Id;
    }

    private async Task<HttpResponseMessage> Lancar<T>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return response;
    }

    private async Task<PainelResponse> Obter(string query)
    {
        var response = await _client.GetAsync($"/api/painel{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PainelResponse>())!;
    }
}
