using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Depositos;
using Financeiro.Application.Entradas;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Application.Transferencias;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Financeiro.Api.Tests.Paineis;

/// <summary>
/// T-32: as séries dos 7 gráficos no <c>GET /painel/series</c>, contra o banco <c>financeiro_test</c> (RF-17, H-12, D-44).
/// Dados fictícios (C-23): valores esperados calculados à mão e consistência cruzada com o <c>GET /painel</c>.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class SeriesPainelEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;
    private const int CategoriaVeiculos = 2;
    private const int CategoriaFinanciamento = 3;
    private const int CategoriaRenegociacoes = 4;
    private const int CategoriaLazer = 9;

    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;
    private int _cofrinhoAri;
    private int _cofrinhoCompartilhado;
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

    /// <summary>Critério da T-32: os 7 gráficos da H-12, cada série com 12 pontos, com e sem lançamentos.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RF17_JsonTemOs7Graficos_ECadaSerieTem12Pontos(bool comLancamentos)
    {
        if (comLancamentos)
        {
            await LancarCenario();
        }

        var json = await _client.GetFromJsonAsync<JsonElement>("/api/painel/series?ano=2027");

        Assert.Equal(
            [
                "entradasESaidas", "evolucaoDoSaldo", "despesasPorCategoria", "gastosPorResponsavel",
                "evolucaoDosCofrinhos", "faturasDosCartoes", "transferencias",
            ],
            json.EnumerateObject().Select(p => p.Name));
        var series = SeriesNumericas(json).ToList();
        // 2 + 3 + 13 categorias + 3 responsáveis + Reservado + 8 cofrinhos + 2 sentidos; no cenário, mais 2 cofrinhos e 2 cartões.
        Assert.Equal(comLancamentos ? 36 : 32, series.Count);
        Assert.All(series, s => Assert.Equal(12, s.GetArrayLength()));
    }

    /// <summary>Critério da T-32: os valores batem com os lançamentos de <see cref="LancarCenario"/>.</summary>
    [Fact]
    public async Task H12_ValoresBatemComOsLancamentos()
    {
        await LancarCenario();

        var series = await ObterSeries(2027);

        Assert.Equal(Meses((1, 3000m), (3, 2000m)), series.EntradasESaidas.Entradas);
        Assert.Equal(Meses((1, 100m), (2, 300m), (3, 360.50m), (12, 90m)), series.EntradasESaidas.Saidas);

        // Fim de 2026: 1.500 − 50. Janeiro: + 3.000 − fatura de 70; abril: − fatura de 150.
        Assert.Equal(
            AteDezembro(4380m, 3880m, 5799.50m, 5649.50m), series.EvolucaoDoSaldo.Disponivel);
        // Boleto 2 × 100, créditos 150 + 80,50 + 90 e o acordo de 60 em 2028.
        Assert.Equal(AteDezembro(580.50m, 480.50m, 300m, 150m), series.EvolucaoDoSaldo.Comprometido);
        Assert.Equal(AteDezembro(3799.50m, 3399.50m, 5499.50m, 5499.50m), series.EvolucaoDoSaldo.SaldoLivre);

        Assert.Equal(13, series.DespesasPorCategoria.Count);
        Assert.Equal(
            series.DespesasPorCategoria.Select(s => s.CategoriaId switch
            {
                CategoriaCasa => Meses((2, 200m), (12, 90m)),
                CategoriaVeiculos => Meses((3, 150m)),
                CategoriaFinanciamento => Meses((1, 100m), (2, 100m), (3, 100m)),
                CategoriaLazer => Meses((3, 110.50m)),
                _ => Meses(),
            }),
            series.DespesasPorCategoria.Select(s => s.Valores.ToArray()));

        Assert.Equal([Pessoa.Ari, Pessoa.Asafe, null], series.GastosPorResponsavel.Select(s => s.Pessoa));
        Assert.Equal(Meses((2, 200m), (3, 150m), (12, 90m)), series.GastosPorResponsavel[0].Valores);
        Assert.Equal(Meses((3, 110.50m)), series.GastosPorResponsavel[1].Valores);
        Assert.Equal(Meses((1, 100m), (2, 100m), (3, 100m)), series.GastosPorResponsavel[2].Valores);

        Assert.Equal(AteDezembro(500m, 800m, 770m), series.EvolucaoDosCofrinhos.Reservado);
        Assert.Equal(AteDezembro(200m, 500m), Cofrinho(series, _cofrinhoAri).Valores);
        Assert.Equal(AteDezembro(300m, 300m, 270m), Cofrinho(series, _cofrinhoCompartilhado).Valores);

        Assert.Equal([_cartaoAri, _cartaoAsafe], series.FaturasDosCartoes.Select(s => s.CartaoId));
        Assert.Equal(Meses((1, 70m), (4, 150m)), series.FaturasDosCartoes[0].Valores);
        Assert.Equal(Meses((3, 80.50m)), series.FaturasDosCartoes[1].Valores);

        Assert.Equal(Meses((3, 40m)), series.Transferencias.AriParaAsafe);
        Assert.Equal(Meses((2, 100m)), series.Transferencias.AsafeParaAri);
    }

    /// <summary>
    /// D-44: com e sem filtros, o ponto do mês de cada série é o valor do <c>GET /painel</c> naquele mês, com a posição
    /// no fim dele. Nas listas, o item entra como filtro a mais; o saldo de cada cofrinho vem do <c>GET /cofrinhos/{id}/saldo</c>.
    /// </summary>
    [Theory]
    [InlineData(2027, null, null, null, false)]
    [InlineData(2026, null, null, null, false)]
    [InlineData(2028, null, null, null, false)]
    [InlineData(2027, Pessoa.Ari, null, null, false)]
    [InlineData(2027, Pessoa.Asafe, null, null, false)]
    [InlineData(2027, null, CategoriaCasa, null, false)]
    [InlineData(2027, null, null, FormaPagamento.Credito, false)]
    [InlineData(2027, null, null, FormaPagamento.BoletoDebitoAuto, false)]
    [InlineData(2027, null, null, null, true)]
    [InlineData(2027, Pessoa.Ari, CategoriaVeiculos, FormaPagamento.Credito, true)]
    public async Task RF17_CadaPonto_EIgualAoPainelNoFimDoMes(
        int ano, Pessoa? pessoa, int? categoriaId, FormaPagamento? forma, bool noCartaoDaAri)
    {
        await LancarCenario();
        var filtro = new Filtro(pessoa, categoriaId, forma, noCartaoDaAri ? _cartaoAri : null);

        var series = await ObterSeries(ano, filtro);

        var painel = await PainelDosMeses(ano, filtro);
        Assert.Equal(painel.Select(p => p.Entradas), series.EntradasESaidas.Entradas);
        Assert.Equal(painel.Select(p => p.Saidas), series.EntradasESaidas.Saidas);
        Assert.Equal(painel.Select(p => p.Disponivel), series.EvolucaoDoSaldo.Disponivel);
        Assert.Equal(painel.Select(p => p.Comprometido), series.EvolucaoDoSaldo.Comprometido);
        Assert.Equal(painel.Select(p => p.SaldoLivre), series.EvolucaoDoSaldo.SaldoLivre);
        Assert.Equal(painel.Select(p => p.Reservado), series.EvolucaoDosCofrinhos.Reservado);

        // As partes somam o todo, então nenhum item ficou de fora da lista.
        Assert.Equal(series.EntradasESaidas.Saidas, Somar(series.DespesasPorCategoria.Select(s => s.Valores)));
        Assert.Equal(series.EntradasESaidas.Saidas, Somar(series.GastosPorResponsavel.Select(s => s.Valores)));
        Assert.Equal(series.EvolucaoDosCofrinhos.Reservado, Somar(series.EvolucaoDosCofrinhos.Cofrinhos.Select(s => s.Valores)));

        int[] categoriasComLancamentos =
            [CategoriaCasa, CategoriaVeiculos, CategoriaFinanciamento, CategoriaRenegociacoes, CategoriaLazer];
        foreach (var serie in series.DespesasPorCategoria.Where(s => categoriasComLancamentos.Contains(s.CategoriaId)))
        {
            var daCategoria = await PainelDosMeses(ano, filtro with { CategoriaId = serie.CategoriaId });
            Assert.Equal(daCategoria.Select(p => p.Saidas), serie.Valores);
        }

        foreach (var serie in series.GastosPorResponsavel.Where(s => s.Pessoa is not null))
        {
            var daPessoa = await PainelDosMeses(ano, filtro with { Pessoa = serie.Pessoa });
            Assert.Equal(daPessoa.Select(p => p.Saidas), serie.Valores);
        }

        foreach (var serie in series.EvolucaoDosCofrinhos.Cofrinhos
            .Where(s => s.CofrinhoId == _cofrinhoAri || s.CofrinhoId == _cofrinhoCompartilhado))
        {
            for (var mes = 1; mes <= 12; mes++)
            {
                var data = new DateOnly(ano, mes, DateTime.DaysInMonth(ano, mes)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var saldo = await _client.GetFromJsonAsync<JsonElement>($"/api/cofrinhos/{serie.CofrinhoId}/saldo?data={data}");
                Assert.Equal(saldo.GetProperty("saldo").GetDecimal(), serie.Valores[mes - 1]);
            }
        }

        // A fatura que vence no mês é o que sai do Comprometido do cartão de uma posição para a outra.
        foreach (var serie in series.FaturasDosCartoes)
        {
            var filtroDoCartao = filtro with { CartaoId = serie.CartaoId };
            var anterior = (await ObterPainel($"?ano={ano}&posicao=inicio{filtroDoCartao.Query}")).Comprometido;
            var posicoes = (await PainelDosMeses(ano, filtroDoCartao)).Select(p => p.Comprometido).ToList();
            Assert.Equal(posicoes.Select((atual, mes) => (mes == 0 ? anterior : posicoes[mes - 1]) - atual), serie.Valores);
        }
    }

    /// <summary>RN-16 e D-44: o que cada filtro não alcança fica igual; as transferências não mudam com nenhum.</summary>
    [Fact]
    public async Task RF17_FiltrosDeSaida_NaoMudamSaldosEntradasCofrinhosNemTransferencias()
    {
        await LancarCenario();
        var semFiltro = await ObterSeries(2027);

        var filtrado = await ObterSeries(2027, new Filtro(null, CategoriaVeiculos, FormaPagamento.Credito, _cartaoAri));
        var daAri = await ObterSeries(2027, new Filtro(Pessoa.Ari, null, null, null));

        Assert.Equal(semFiltro.EntradasESaidas.Entradas, filtrado.EntradasESaidas.Entradas);
        Assert.Equal(semFiltro.EvolucaoDoSaldo.Disponivel, filtrado.EvolucaoDoSaldo.Disponivel);
        Assert.Equivalent(semFiltro.EvolucaoDosCofrinhos, filtrado.EvolucaoDosCofrinhos, strict: true);
        Assert.Equivalent(semFiltro.Transferencias, filtrado.Transferencias, strict: true);
        Assert.Equivalent(semFiltro.Transferencias, daAri.Transferencias, strict: true);

        Assert.Equal(Meses((3, 150m)), filtrado.EntradasESaidas.Saidas);
        Assert.Equal(Meses((4, 150m)), Assert.Single(filtrado.FaturasDosCartoes).Valores);
        Assert.Equal([_cartaoAri], daAri.FaturasDosCartoes.Select(s => s.CartaoId));
        Assert.Contains(daAri.EvolucaoDosCofrinhos.Cofrinhos, s => s.CofrinhoId == _cofrinhoAri);
        Assert.DoesNotContain(daAri.EvolucaoDosCofrinhos.Cofrinhos, s => s.CofrinhoId == _cofrinhoCompartilhado);
    }

    /// <summary>B-04, B-05 e D-44: categoria e cofrinho desativados continuam nos gráficos.</summary>
    [Fact]
    public async Task RF17_ItensDesativados_ContinuamNasSeries()
    {
        await LancarCenario();
        var antes = await ObterSeries(2027);

        foreach (var rota in new[] { $"/api/categorias/{CategoriaLazer}/desativar", $"/api/cofrinhos/{_cofrinhoAri}/desativar" })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync(rota, null)).StatusCode);
        }

        Assert.Equivalent(antes, await ObterSeries(2027), strict: true);
    }

    /// <summary>B-08: filtro sem lançamentos dá séries zeradas (ou lista vazia, se o item não existe), sem erro.</summary>
    [Fact]
    public async Task B08_FiltroSemLancamentos_DevolveZeros_SemErro()
    {
        await LancarCenario();

        var series = await ObterSeries(2027, new Filtro(null, 999999, null, null));

        Assert.Equal(Meses(), series.EntradasESaidas.Saidas);
        Assert.Equal(Meses(), series.EvolucaoDoSaldo.Comprometido);
        Assert.Empty(series.DespesasPorCategoria);
        Assert.All(series.GastosPorResponsavel, s => Assert.Equal(Meses(), s.Valores));
        Assert.All(series.FaturasDosCartoes, s => Assert.Equal(Meses(), s.Valores));
        Assert.Empty((await ObterSeries(2027, new Filtro(null, null, null, 999999))).FaturasDosCartoes);
    }

    [Theory]
    [InlineData("", "ano")]
    [InlineData("?ano=1", "ano")]
    [InlineData("?ano=9999", "ano")]
    [InlineData("?ano=2027&pessoa=99", "pessoa")]
    [InlineData("?ano=2027&forma=99", "forma")]
    public async Task RF17_ParametroInvalido_Retorna400ComOCampo(string query, string campo)
    {
        var response = await _client.GetAsync($"/api/painel/series{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([campo], problem!.Errors.Keys);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(9998)]
    public async Task RF17_AnosLimite_SaoAceitos(int ano) => await ObterSeries(ano);

    /// <summary>
    /// Saldos iniciais: Ari 1.000, Asafe 500, cofrinho da Ari 200 e Compartilhado 300. Cartão da Ari fecha dia 10 e vence
    /// dia 17; o do Asafe não tem dias. Em dezembro de 2026, PIX de 50 e crédito de 70 da Ari (fatura de janeiro). Em 2027:
    /// entradas de 3.000 (Ari, janeiro) e 2.000 (Asafe, março); financiamento de 100 no boleto, de janeiro a março; em
    /// fevereiro, PIX de 200 da Ari, depósito de 300 dela no cofrinho e 100 do Asafe para ela; em março, 40 dela para ele,
    /// 30 pagos por ele com o Compartilhado, crédito de 150 da Ari (fatura de abril) e de 80,50 do Asafe; em dezembro,
    /// crédito de 90 da Ari (fatura de janeiro de 2028). Em fevereiro de 2028, acordo de 60 por PIX do Asafe.
    /// </summary>
    private async Task LancarCenario()
    {
        var configuracao = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2027, 1000m, 500m));
        Assert.Equal(HttpStatusCode.OK, configuracao.StatusCode);
        _cofrinhoAri = await Lancar("/api/cofrinhos", new CriarCofrinhoRequest("Teste Ari", TitularCofrinho.Ari, null, 200m, 0m));
        _cofrinhoCompartilhado = await Lancar("/api/cofrinhos",
            new CriarCofrinhoRequest("Teste casal", TitularCofrinho.Compartilhado, null, 300m, 0m));
        _cartaoAri = await Lancar("/api/cartoes", new CriarCartaoRequest("Teste Ari", Pessoa.Ari, 10, 17));
        _cartaoAsafe = await Lancar("/api/cartoes", new CriarCartaoRequest("Teste Asafe", Pessoa.Asafe, null, null));

        await Lancar("/api/entradas", new EntradaRequest(new(2027, 1, 5), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari, null));
        await Lancar("/api/entradas", new EntradaRequest(new(2027, 3, 31), TipoEntrada.SalarioFixo, 2000m, Pessoa.Asafe, null));

        await LancarSaida(new(new(2026, 12, 20), CategoriaCasa, "Mercado", 50m, FormaPagamento.Pix, Pessoa.Ari));
        await LancarSaida(new(new(2026, 12, 20), CategoriaCasa, "Panela", 70m, FormaPagamento.Credito, CartaoId: _cartaoAri));
        var vencimento = new DateOnly(2027, 1, 10);
        await LancarSaida(new(vencimento, CategoriaFinanciamento, "Moto", 100m, FormaPagamento.BoletoDebitoAuto,
            Vencimento: vencimento, Parcelas: 3));
        await LancarSaida(new(new(2027, 2, 10), CategoriaCasa, "Mercado", 200m, FormaPagamento.Pix, Pessoa.Ari));
        await LancarSaida(new(new(2027, 3, 5), CategoriaLazer, "Cinema", 30m, FormaPagamento.Cofrinho,
            CofrinhoId: _cofrinhoCompartilhado, PessoaCofrinho: Pessoa.Asafe));
        await LancarSaida(new(new(2027, 3, 20), CategoriaVeiculos, "Bateria", 150m, FormaPagamento.Credito, CartaoId: _cartaoAri));
        await LancarSaida(new(new(2027, 3, 25), CategoriaLazer, "Passeio", 80.50m, FormaPagamento.Credito, CartaoId: _cartaoAsafe));
        await LancarSaida(new(new(2027, 12, 20), CategoriaCasa, "Ceia", 90m, FormaPagamento.Credito, CartaoId: _cartaoAri));
        await LancarSaida(new(new(2028, 2, 10), CategoriaRenegociacoes, "Acordo", 60m, FormaPagamento.Pix, Pessoa.Asafe));

        await Lancar($"/api/cofrinhos/{_cofrinhoAri}/depositos", new DepositoRequest(new(2027, 2, 15), 300m, Pessoa.Ari));
        await Lancar("/api/transferencias", new TransferenciaRequest(new(2027, 2, 20), 100m, "Ajuste", Pessoa.Asafe, Pessoa.Ari));
        await Lancar("/api/transferencias", new TransferenciaRequest(new(2027, 3, 5), 40m, "Ajuste", Pessoa.Ari, Pessoa.Asafe));
    }

    private async Task LancarSaida(SaidaRequest saida)
    {
        var response = await _client.PostAsJsonAsync("/api/saidas", saida);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Lança e devolve o id criado.</summary>
    private async Task<int> Lancar<T>(string rota, T corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<SeriesPainelResponse> ObterSeries(int ano, Filtro? filtro = null)
    {
        var response = await _client.GetAsync($"/api/painel/series?ano={ano}{filtro?.Query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SeriesPainelResponse>())!;
    }

    private async Task<PainelResponse> ObterPainel(string query)
    {
        var response = await _client.GetAsync($"/api/painel{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PainelResponse>())!;
    }

    /// <summary>O <c>GET /painel</c> de cada mês, com a posição no fim dele.</summary>
    private async Task<List<PainelResponse>> PainelDosMeses(int ano, Filtro filtro)
    {
        var painel = new List<PainelResponse>();
        for (var mes = 1; mes <= 12; mes++)
        {
            painel.Add(await ObterPainel($"?ano={ano}&mes={mes}&posicao={mes}{filtro.Query}"));
        }

        return painel;
    }

    private static SerieDoCofrinhoResponse Cofrinho(SeriesPainelResponse series, int id) =>
        series.EvolucaoDosCofrinhos.Cofrinhos.Single(s => s.CofrinhoId == id);

    /// <summary>12 valores: os informados, por mês, e zero nos demais.</summary>
    private static decimal[] Meses(params (int Mes, decimal Valor)[] valores)
    {
        var meses = new decimal[12];
        foreach (var (mes, valor) in valores)
        {
            meses[mes - 1] = valor;
        }

        return meses;
    }

    /// <summary>Saldos a partir de janeiro; o último informado vale até dezembro.</summary>
    private static decimal[] AteDezembro(params decimal[] valores) =>
        [.. valores, .. Enumerable.Repeat(valores[^1], 12 - valores.Length)];

    private static IEnumerable<decimal> Somar(IEnumerable<IReadOnlyList<decimal>> series) =>
        series.Aggregate(new decimal[12], (soma, valores) => soma.Zip(valores, (a, b) => a + b).ToArray());

    /// <summary>Todas as listas de números do JSON, em qualquer nível.</summary>
    private static IEnumerable<JsonElement> SeriesNumericas(JsonElement json) => json.ValueKind switch
    {
        JsonValueKind.Object => json.EnumerateObject().SelectMany(p => SeriesNumericas(p.Value)),
        JsonValueKind.Array when json.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Object) =>
            json.EnumerateArray().SelectMany(SeriesNumericas),
        JsonValueKind.Array => [json],
        _ => [],
    };

    private sealed record Filtro(Pessoa? Pessoa, int? CategoriaId, FormaPagamento? Forma, int? CartaoId)
    {
        public string Query => string.Concat(
            Pessoa is { } p ? $"&pessoa={(int)p}" : "",
            CategoriaId is { } c ? $"&categoriaId={c}" : "",
            Forma is { } f ? $"&forma={(int)f}" : "",
            CartaoId is { } k ? $"&cartaoId={k}" : "");
    }
}
