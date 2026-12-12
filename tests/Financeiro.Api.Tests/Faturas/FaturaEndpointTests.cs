using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Faturas;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;
using Financeiro.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Faturas;

/// <summary>
/// T-29: faturas de cartão contra o banco <c>financeiro_test</c> (RF-18, RN-08, RN-17, PA-10, PA-12, B-11, B-13, D-09 a D-13,
/// D-41). Cartões e compras são lançados pela API; a configuração é gravada direto pelo contexto. O saldo da conta e os
/// alertas, que ainda não têm endpoint (T-30 e T-34), são calculados com o <see cref="SaldoContaCalculator"/> e o
/// <see cref="AlertaCalculator"/> sobre o que ficou gravado.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class FaturaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;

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

    // RF-18: listar

    /// <summary>Critério da T-29: a fatura mostra total, fechamento e vencimento (RN-08, PA-10, CA-15).</summary>
    [Fact]
    public async Task RF18_FaturaMostraTotalFechamentoEVencimento()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        var compra1 = await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);
        var compra2 = await Comprar(cartao, new DateOnly(2027, 3, 10), 50.25m); // no dia do fechamento: fatura de março
        var compraAbril = await Comprar(cartao, new DateOnly(2027, 3, 11), 30m); // depois do fechamento: fatura de abril

        var faturas = await Listar(cartao, "?ano=2027");

        Assert.Equal(2, faturas.Count);
        var marco = faturas[0];
        Assert.Equal(new DateOnly(2027, 3, 1), marco.MesReferencia);
        Assert.Equal(150.25m, marco.Total);
        Assert.Equal(new DateOnly(2027, 3, 10), marco.Fechamento);
        Assert.Equal(new DateOnly(2027, 3, 17), marco.Vencimento);
        Assert.False(marco.Paga);
        Assert.Null(marco.DataPagamento);
        Assert.Equal([compra1.Id, compra2.Id], marco.Compras.Select(c => c.Id));
        Assert.Equal(cartao, marco.CartaoId);

        var abril = faturas[1];
        Assert.Equal(new DateOnly(2027, 4, 1), abril.MesReferencia);
        Assert.Equal(30m, abril.Total);
        Assert.Equal(new DateOnly(2027, 4, 10), abril.Fechamento);
        Assert.Equal(new DateOnly(2027, 4, 17), abril.Vencimento);
        Assert.Equal([compraAbril.Id], abril.Compras.Select(c => c.Id));
    }

    [Fact]
    public async Task RF18_ComprasDeMesesDeReferenciaDiferentesEDeOutroCartao_NaoSeMisturam()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        var outroCartao = await CriarCartao(Pessoa.Asafe, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);
        var abril = await Comprar(cartao, new DateOnly(2027, 4, 5), 40m);
        await Comprar(cartao, new DateOnly(2027, 12, 20), 70m); // fecha em janeiro de 2028
        await Comprar(outroCartao, new DateOnly(2027, 4, 6), 999m);
        await _client.PostAsJsonAsync("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 4, 7), CategoriaCasa, "Pix", 5m, FormaPagamento.Pix, Pessoa.Ari));

        var soAbril = await Listar(cartao, "?ano=2027&mes=4");

        var fatura = Assert.Single(soAbril);
        Assert.Equal(40m, fatura.Total);
        Assert.Equal([abril.Id], fatura.Compras.Select(c => c.Id));
        Assert.Equal([new DateOnly(2027, 3, 1), new DateOnly(2027, 4, 1)], (await Listar(cartao, "?ano=2027")).Select(f => f.MesReferencia));
        Assert.Equal(70m, Assert.Single(await Listar(cartao, "?ano=2028")).Total);
        Assert.Empty(await Listar(cartao, "?ano=2027&mes=5"));
        Assert.Equal(999m, Assert.Single(await Listar(outroCartao, "?ano=2027")).Total);
    }

    /// <summary>D-10: cartão sem dias mostra total e compras, com fechamento e vencimento nulos.</summary>
    [Fact]
    public async Task RF18_CartaoSemDias_MostraTotalECompras_SemFechamentoNemVencimento()
    {
        var cartao = await CriarCartao(Pessoa.Asafe, null, null);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 10m);
        await Comprar(cartao, new DateOnly(2027, 3, 28), 20m);

        var fatura = Assert.Single(await Listar(cartao, "?ano=2027"));

        Assert.Equal(new DateOnly(2027, 3, 1), fatura.MesReferencia);
        Assert.Equal(30m, fatura.Total);
        Assert.Null(fatura.Fechamento);
        Assert.Null(fatura.Vencimento);
        Assert.Equal(2, fatura.Compras.Count);
    }

    /// <summary>D-33 e D-41: cada parcela no crédito entra na fatura da sua data.</summary>
    [Fact]
    public async Task RF18_SerieParceladaNoCredito_CadaParcelaEntraNaFaturaCerta()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        var response = await _client.PostAsJsonAsync("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 3, 15), CategoriaCasa, "Geladeira", 300m, FormaPagamento.Credito,
            CartaoId: cartao, Vencimento: new DateOnly(2027, 3, 15), Parcelas: 3));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await Comprar(cartao, new DateOnly(2027, 4, 2), 25m);

        var faturas = await Listar(cartao, "?ano=2027");

        // Parcelas nos dias 15 de março, abril e maio: depois do fechamento (10), entram em abril, maio e junho.
        Assert.Equal(
            [new DateOnly(2027, 4, 1), new DateOnly(2027, 5, 1), new DateOnly(2027, 6, 1)],
            faturas.Select(f => f.MesReferencia));
        Assert.Equal([325m, 300m, 300m], faturas.Select(f => f.Total));
        Assert.Equal([1, 2, 3], faturas.Select(f => f.Compras.Single(c => c.SerieId is not null).NumeroParcela!.Value));
        Assert.Equal(
            [new DateOnly(2027, 4, 17), new DateOnly(2027, 5, 17), new DateOnly(2027, 6, 17)],
            faturas.Select(f => f.Vencimento!.Value));
    }

    /// <summary>B-13 e D-41: o vencimento vem das compras gravadas; mudar os dias do cartão não o recalcula.</summary>
    [Fact]
    public async Task RF18_MudarOsDiasDoCartao_NaoAlteraOVencimentoDeFaturaJaLancada()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);

        var put = await _client.PutAsJsonAsync($"/api/cartoes/{cartao}", new EditarCartaoRequest("Cartão Ari", Pessoa.Ari, 5, 25));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var depois = await Comprar(cartao, new DateOnly(2027, 3, 4), 10m); // dias novos: fatura de março, vence 25/03

        var marco = Assert.Single(await Listar(cartao, "?ano=2027"));

        Assert.Equal(new DateOnly(2027, 3, 17), marco.Vencimento); // o mais cedo dos gravados, como no D-11
        Assert.Equal(new DateOnly(2027, 3, 25), marco.Compras.Single(c => c.Id == depois.Id).FaturaVencimento);
        Assert.Equal(110m, marco.Total);
        // Limitação registrada no D-41: o fechamento é calculado com o dia atual do cartão.
        Assert.Equal(new DateOnly(2027, 3, 5), marco.Fechamento);
    }

    // PA-12 e D-11: pagar

    [Fact]
    public async Task PA12_PagarAFatura_NaoMudaOSaldoDaConta()
    {
        await GravarConfiguracao(1000m, 500m);
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);
        var antesNoVencimento = await SaldoDaConta(Pessoa.Ari, new DateOnly(2027, 3, 17));
        var antesNoFimDoAno = await SaldoDaConta(Pessoa.Ari, new DateOnly(2027, 12, 31));
        var antesAntesDoVencimento = await SaldoDaConta(Pessoa.Ari, new DateOnly(2027, 3, 16));
        Assert.Equal(900m, antesNoVencimento);
        Assert.Equal(1000m, antesAntesDoVencimento);

        var paga = await Pagar(cartao, "2027-03", new DateOnly(2027, 3, 12));

        Assert.True(paga.Paga);
        Assert.Equal(new DateOnly(2027, 3, 12), paga.DataPagamento);
        Assert.Equal(100m, paga.Total);
        Assert.Equal(antesNoVencimento, await SaldoDaConta(Pessoa.Ari, new DateOnly(2027, 3, 17)));
        Assert.Equal(antesNoFimDoAno, await SaldoDaConta(Pessoa.Ari, new DateOnly(2027, 12, 31)));
        Assert.Equal(antesAntesDoVencimento, await SaldoDaConta(Pessoa.Ari, new DateOnly(2027, 3, 16)));
        Assert.Equal(500m, await SaldoDaConta(Pessoa.Asafe, new DateOnly(2027, 12, 31)));
    }

    /// <summary>RN-17 e D-11: com o pagamento gravado, o <see cref="AlertaCalculator"/> não alerta mais a fatura.</summary>
    [Fact]
    public async Task D11_PagarAFatura_TiraOAlerta()
    {
        await GravarConfiguracao(1000m, 1000m);
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);
        await Comprar(cartao, new DateOnly(2027, 4, 5), 40m);
        var hoje = new DateOnly(2027, 3, 20);

        var antes = await AlertasDeFatura(hoje);
        Assert.Equal([(TipoAlerta.Vencida, (DateOnly?)new DateOnly(2027, 3, 17))], antes.Select(a => (a.Tipo, a.Vencimento)));

        await Pagar(cartao, "2027-03", new DateOnly(2027, 3, 18));

        Assert.Empty(await AlertasDeFatura(hoje));
        // A fatura de abril continua alertando quando chega perto do vencimento.
        Assert.Equal([TipoAlerta.VenceEmBreve], (await AlertasDeFatura(new DateOnly(2027, 4, 15))).Select(a => a.Tipo));
    }

    [Fact]
    public async Task D11_PagarDeNovo_EhIdempotente_ECorrigeAData()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);

        await Pagar(cartao, "2027-03", new DateOnly(2027, 3, 15));
        var mesmaData = await Pagar(cartao, "2027-03", new DateOnly(2027, 3, 15));
        Assert.Equal(new DateOnly(2027, 3, 15), mesmaData.DataPagamento);

        var corrigida = await Pagar(cartao, "2027-03", new DateOnly(2027, 3, 16));

        Assert.Equal(new DateOnly(2027, 3, 16), corrigida.DataPagamento);
        Assert.Equal(new DateOnly(2027, 3, 16), Assert.Single(await Listar(cartao, "?ano=2027")).DataPagamento);
        await using var context = database.CreateContext(TimeProvider.System);
        var pagamento = Assert.Single(await context.FaturaPagamentos.ToListAsync());
        Assert.Equal(new DateOnly(2027, 3, 1), pagamento.MesReferencia);
    }

    [Fact]
    public async Task D11_PagarFaturaSemCompras_Devolve422_ENadaEhGravado()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);

        var response = await PostPagar(cartao, "2027-05", new DateOnly(2027, 5, 1));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(FaturaService.FaturaSemComprasMessage, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        await AssertNenhumPagamento();
    }

    /// <summary>D-41 (suposição): o cartão sem dias pode ter a fatura marcada como paga; ele não gera alerta de qualquer forma.</summary>
    [Fact]
    public async Task D11_CartaoSemDias_PodeSerPago_ENaoGeraAlerta()
    {
        await GravarConfiguracao(1000m, 1000m);
        var cartao = await CriarCartao(Pessoa.Asafe, null, null);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 10m);
        Assert.Empty(await AlertasDeFatura(new DateOnly(2027, 3, 20)));

        var paga = await Pagar(cartao, "2027-03", new DateOnly(2027, 3, 6));

        Assert.True(paga.Paga);
        Assert.Null(paga.Vencimento);
    }

    // 404 e 400 (D-19)

    [Fact]
    public async Task RF18_CartaoInexistente_Devolve404_NaListagemENoPagamento()
    {
        var get = await _client.GetAsync("/api/cartoes/9999/faturas?ano=2027");
        var post = await PostPagar(9999, "2027-03", new DateOnly(2027, 3, 10));
        var postComCorpoInvalido = await _client.PostAsJsonAsync("/api/cartoes/9999/faturas/xx/pagar", new PagarFaturaRequest(null));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, postComCorpoInvalido.StatusCode);
        Assert.Equal(FaturaService.CartaoNaoEncontradoMessage, (await get.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    [Theory]
    [InlineData("", "ano")]
    [InlineData("?mes=3", "ano")]
    [InlineData("?ano=0", "ano")]
    [InlineData("?ano=10000", "ano")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=2027&mes=0", "mes")]
    public async Task RF18_ListarComFiltroInvalido_Devolve400(string query, string campo)
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);

        var response = await _client.GetAsync($"/api/cartoes/{cartao}/faturas{query}");

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    [Theory]
    [InlineData("2027-13")]
    [InlineData("2027-00")]
    [InlineData("0000-03")]
    [InlineData("2027-3")]
    [InlineData("2027-03-01")]
    [InlineData("marco")]
    public async Task D11_MesReferenciaForaDoFormatoOuDoIntervalo_Devolve400_ENadaEhGravado(string mesReferencia)
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);

        var response = await PostPagar(cartao, mesReferencia, new DateOnly(2027, 3, 10));

        var problem = await AssertValidacao(response);
        Assert.Equal(["mesReferencia"], problem.Errors.Keys);
        Assert.Equal([FaturaService.MesReferenciaInvalidoMessage], problem.Errors["mesReferencia"]);
        await AssertNenhumPagamento();
    }

    [Fact]
    public async Task D11_PagarSemDataDePagamento_Devolve400_ENadaEhGravado()
    {
        var cartao = await CriarCartao(Pessoa.Ari, 10, 17);
        await Comprar(cartao, new DateOnly(2027, 3, 5), 100m);

        var response = await _client.PostAsJsonAsync($"/api/cartoes/{cartao}/faturas/2027-03/pagar", new PagarFaturaRequest(null));

        Assert.Equal([FaturaService.DataPagamentoObrigatoriaMessage], (await AssertValidacao(response)).Errors["dataPagamento"]);
        await AssertNenhumPagamento();
    }

    // Auxiliares

    private async Task<int> CriarCartao(Pessoa pessoa, int? diaFechamento, int? diaVencimento)
    {
        var response = await _client.PostAsJsonAsync("/api/cartoes",
            new CriarCartaoRequest($"Cartão {pessoa} {Guid.NewGuid():N}"[..30], pessoa, diaFechamento, diaVencimento));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CartaoResponse>())!.Id;
    }

    private async Task<SaidaResponse> Comprar(int cartaoId, DateOnly data, decimal valor)
    {
        var response = await _client.PostAsJsonAsync("/api/saidas", new SaidaRequest(
            data, CategoriaCasa, "Compra", valor, FormaPagamento.Credito, CartaoId: cartaoId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
    }

    private async Task<List<FaturaResponse>> Listar(int cartaoId, string query)
    {
        var response = await _client.GetAsync($"/api/cartoes/{cartaoId}/faturas{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<FaturaResponse>>())!;
    }

    private Task<HttpResponseMessage> PostPagar(int cartaoId, string mesReferencia, DateOnly dataPagamento) =>
        _client.PostAsJsonAsync($"/api/cartoes/{cartaoId}/faturas/{mesReferencia}/pagar", new PagarFaturaRequest(dataPagamento));

    private async Task<FaturaResponse> Pagar(int cartaoId, string mesReferencia, DateOnly dataPagamento)
    {
        var response = await PostPagar(cartaoId, mesReferencia, dataPagamento);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FaturaResponse>())!;
    }

    private async Task<MovimentosRegistrados> Movimentos(FinanceiroDbContext context)
    {
        var configuracao = await context.Configuracoes.AsNoTracking().SingleAsync();
        return new MovimentosRegistrados(
            configuracao.SaldoInicialContaAri,
            configuracao.SaldoInicialContaAsafe,
            await context.Entradas.AsNoTracking().ToListAsync(),
            await context.Saidas.AsNoTracking().ToListAsync(),
            await context.DepositosCofrinho.AsNoTracking().ToListAsync(),
            await context.Transferencias.AsNoTracking().ToListAsync());
    }

    /// <summary>RN-02 e RN-08: saldo da conta calculado com os movimentos gravados (C-09: nada de saldo é gravado).</summary>
    private async Task<decimal> SaldoDaConta(Pessoa pessoa, DateOnly data)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var movimentos = await Movimentos(context);
        return SaldoContaCalculator.Calcular(
            pessoa, movimentos.SaldoInicialDaConta(pessoa), data,
            movimentos.Entradas, movimentos.Saidas, movimentos.Depositos, movimentos.Transferencias);
    }

    /// <summary>RN-17: alertas de fatura calculados pelo <see cref="AlertaCalculator"/> com os dados gravados.</summary>
    private async Task<List<Alerta>> AlertasDeFatura(DateOnly hoje)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var alertas = AlertaCalculator.Calcular(
            hoje,
            await Movimentos(context),
            await context.Cofrinhos.AsNoTracking().ToListAsync(),
            await context.Cartoes.AsNoTracking().ToListAsync(),
            await context.FaturaPagamentos.AsNoTracking().ToListAsync());
        return alertas.Where(a => a.Tipo != TipoAlerta.SaldoNegativo).ToList();
    }

    private async Task AssertNenhumPagamento()
    {
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(0, await context.FaturaPagamentos.CountAsync());
    }

    private async Task GravarConfiguracao(decimal saldoAri, decimal saldoAsafe)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Configuracoes.Add(Configuracao.Criar(2027, saldoAri, saldoAsafe));
        await context.SaveChangesAsync();
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }
}
