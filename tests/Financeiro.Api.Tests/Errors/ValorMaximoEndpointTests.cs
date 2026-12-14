using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financeiro.Api.Errors;
using Financeiro.Api.Tests.Importacoes;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Importacoes;

namespace Financeiro.Api.Tests.Errors;

/// <summary>
/// T-49a: dinheiro acima de R$ 999.999.999.999,99 devolve 400, e não 500, em todos os campos (C-10, C-15, D-29, D-66).
/// Cartão não tem campo de dinheiro. Os cofrinhos 1 (da Ari) e 4 (do Asafe) vêm da carga inicial (D-27).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class ValorMaximoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const decimal Maximo = 999_999_999_999.99m;
    private const decimal AcimaDoMaximo = 1_000_000_000_000m;
    private const string Mensagem = "Valor acima do máximo permitido: R$ 999.999.999.999,99.";

    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database).EnsureTestDatabase();
        _client = _factory.CreateClient();
        await Gravar(HttpMethod.Put, "/api/configuracao", Configuracao(Maximo, Maximo), HttpStatusCode.OK);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    public static TheoryData<string, string> Lancamentos => new()
    {
        { "/api/entradas", "entrada" },
        { "/api/saidas", "saida" },
        { "/api/saidas", "serie" },
        { "/api/cofrinhos/1/depositos", "deposito" },
        { "/api/transferencias", "transferencia" },
    };

    [Theory]
    [MemberData(nameof(Lancamentos))]
    public async Task T49A_PostLancamento_ComValorNoLimite_EhAceitoEGravadoSemArredondar(string url, string tipo)
    {
        var gravado = await Gravar(HttpMethod.Post, url, Corpo(tipo, Maximo), HttpStatusCode.Created);

        Assert.Equal(Maximo, gravado.GetProperty("valor").GetDecimal());
        var lista = url.Replace("cofrinhos/1/", string.Empty) + "?ano=2027&mes=3";
        var lido = Assert.Single((await _client.GetFromJsonAsync<JsonElement>(lista)).EnumerateArray());
        Assert.Equal(Maximo, lido.GetProperty("valor").GetDecimal());
    }

    [Theory]
    [MemberData(nameof(Lancamentos))]
    public async Task T49A_PostLancamento_AcimaDoMaximo_Devolve400ENaoGrava(string url, string tipo)
    {
        await AssertAcimaDoMaximo(HttpMethod.Post, url, valor => Corpo(tipo, valor), "valor");

        var lista = url.Replace("cofrinhos/1/", string.Empty) + "?ano=2027&mes=3";
        Assert.Empty((await _client.GetFromJsonAsync<JsonElement>(lista)).EnumerateArray());
    }

    [Theory]
    [InlineData("/api/entradas", "entrada", "/api/entradas")]
    [InlineData("/api/saidas", "saida", "/api/saidas")]
    [InlineData("/api/cofrinhos/1/depositos", "deposito", "/api/depositos")]
    [InlineData("/api/transferencias", "transferencia", "/api/transferencias")]
    public async Task T49A_PutLancamento_AceitaOLimite_ERecusaAcimaDele(string criar, string tipo, string editar)
    {
        var criado = await Gravar(HttpMethod.Post, criar, Corpo(tipo, 10m), HttpStatusCode.Created);
        var url = $"{editar}/{criado.GetProperty("id").GetInt32()}";

        await AssertAcimaDoMaximo(HttpMethod.Put, url, valor => Corpo(tipo, valor), "valor");

        var editado = await Gravar(HttpMethod.Put, url, Corpo(tipo, Maximo), HttpStatusCode.OK);
        Assert.Equal(Maximo, editado.GetProperty("valor").GetDecimal());
    }

    [Fact]
    public async Task T49A_Cofrinho_SaldoInicialEMeta_AceitamOLimite_ERecusamAcimaDele()
    {
        const string url = "/api/cofrinhos";
        await AssertAcimaDoMaximo(HttpMethod.Post, url, valor => Cofrinho(valor, 0m), "saldoInicial");
        await AssertAcimaDoMaximo(HttpMethod.Post, url, valor => Cofrinho(0m, valor), "meta");

        var criado = await Gravar(HttpMethod.Post, url, Cofrinho(Maximo, Maximo), HttpStatusCode.Created);
        Assert.Equal(Maximo, criado.GetProperty("saldoInicial").GetDecimal());
        Assert.Equal(Maximo, criado.GetProperty("meta").GetDecimal());

        await AssertAcimaDoMaximo(
            HttpMethod.Put, $"{url}/{criado.GetProperty("id").GetInt32()}", valor => Cofrinho(0m, valor), "meta");
    }

    /// <summary>O limite aceito já é conferido ao preparar cada teste.</summary>
    [Fact]
    public async Task T49A_Configuracao_SaldosIniciaisAcimaDoMaximo_Devolvem400()
    {
        const string url = "/api/configuracao";
        await AssertAcimaDoMaximo(HttpMethod.Put, url, valor => Configuracao(valor, 0m), "saldoInicialContaAri");
        await AssertAcimaDoMaximo(HttpMethod.Put, url, valor => Configuracao(0m, valor), "saldoInicialContaAsafe");

        var configuracao = await _client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(Maximo, configuracao.GetProperty("saldoInicialContaAri").GetDecimal());
    }

    /// <summary>B-09: na importação, a linha acima do máximo é ignorada com motivo, e as outras entram.</summary>
    [Fact]
    public async Task T49A_Importacao_LinhaAcimaDoMaximo_EhIgnoradaComMotivo()
    {
        using var planilha = new PlanilhaFicticia();
        planilha
            .Entrada(4, "ARI", "Enorme", (1, 1e12, "PIX Ari"))
            .Entrada(5, "ARI", "Salário", (1, 3000, "PIX Ari"));
        using var conteudo = new MultipartFormDataContent
        {
            { new ByteArrayContent(planilha.Salvar()), "arquivo", "planilha.xlsx" },
        };

        var response = await _client.PostAsync("/api/importacao?ano=2027", conteudo);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var relatorio = await response.Content.ReadFromJsonAsync<ImportacaoResponse>();
        var entradas = relatorio!.Abas.Single(a => a.Aba == "ENTRADAS");
        Assert.Equal([5], entradas.Importadas.Select(i => i.Linha));
        Assert.Equal($"Valor inválido: {Mensagem}", Assert.Single(entradas.Ignoradas).Motivo);
    }

    private static object Corpo(string tipo, decimal valor) => tipo switch
    {
        "entrada" => new { data = "2027-03-05", tipo = 1, valor, pessoa = 1 },
        "saida" => new { data = "2027-03-05", categoriaId = 1, descricao = "Casa", valor, forma = 1, pessoa = 1 },
        "serie" => new
        {
            data = "2027-03-05", categoriaId = 1, descricao = "Casa", valor, forma = 1, pessoa = 1,
            vencimento = "2027-03-10", parcelas = 2,
        },
        "deposito" => new { data = "2027-03-05", valor },
        "transferencia" => new { data = "2027-03-05", valor, descricao = "Acerto", origem = 1, destino = 2 },
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    private static object Cofrinho(decimal saldoInicial, decimal meta) =>
        new { nome = "Viagem", titular = 1, saldoInicial, meta };

    private static object Configuracao(decimal ari, decimal asafe) =>
        new { anoInicial = 2027, saldoInicialContaAri = ari, saldoInicialContaAsafe = asafe };

    private async Task<JsonElement> Gravar(HttpMethod metodo, string url, object corpo, HttpStatusCode esperado)
    {
        var response = await Enviar(metodo, url, corpo);

        Assert.Equal(esperado, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>Um centavo acima do limite, um valor que cabe na coluna e outro que não cabe nela.</summary>
    private async Task AssertAcimaDoMaximo(HttpMethod metodo, string url, Func<decimal, object> corpo, string campo)
    {
        foreach (var valor in new[] { AcimaDoMaximo, 1e15m, 1e20m })
        {
            var response = await Enviar(metodo, url, corpo(valor));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(ApiExceptionHandler.ValidationTitle, problem.GetProperty("title").GetString());
            Assert.Equal(Mensagem, problem.GetProperty("errors").GetProperty(campo)[0].GetString());
        }
    }

    private Task<HttpResponseMessage> Enviar(HttpMethod metodo, string url, object corpo) =>
        _client.SendAsync(new HttpRequestMessage(metodo, url) { Content = JsonContent.Create(corpo) });
}
