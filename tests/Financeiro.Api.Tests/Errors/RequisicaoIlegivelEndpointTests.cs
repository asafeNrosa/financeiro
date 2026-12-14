using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Financeiro.Api.Errors;
using Financeiro.Api.Tests.Persistence;

namespace Financeiro.Api.Tests.Errors;

/// <summary>
/// T-49a: requisição que não dá para ler devolve 400 com ProblemDetails em português, igual em qualquer ambiente
/// (C-15, D-19, D-66). Em Development, o ASP.NET lança a falha; antes, ela virava 500.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class RequisicaoIlegivelEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    public static TheoryData<string> Ambientes => new() { "Development", "Testing", "Production" };

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [MemberData(nameof(Ambientes))]
    public async Task T49A_JsonComTipoErradoOuQuebrado_Devolve400EmPortugues_ENaoGrava(string ambiente)
    {
        await using var factory = new TestApiFactory(database, environment: ambiente).EnsureTestDatabase();
        using var client = factory.CreateClient();

        foreach (var (url, corpo) in new[]
        {
            ("/api/cartoes", """{ "nome": "Nubank", "pessoa": 1, "diaFechamento": 1.5, "diaVencimento": 10 }"""),
            ("/api/cartoes", """{ "nome": "Nubank", "pessoa": 1, """),
            ("/api/cartoes", ""),
            ("/api/entradas", """{ "data": "2027-13-45", "tipo": 1, "valor": 10, "pessoa": 1 }"""),
            ("/api/entradas", """{ "data": "2027-03-05", "tipo": 1, "valor": "dez", "pessoa": 1 }"""),
            ("/api/entradas", """{ "data": "2027-03-05", "tipo": 1, "valor": 1e400, "pessoa": 1 }"""),
        })
        {
            var response = await client.PostAsync(url, new StringContent(corpo, Encoding.UTF8, "application/json"));

            await AssertIlegivel(response);
        }

        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/cartoes")).EnumerateArray());
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/entradas?ano=2027")).EnumerateArray());
    }

    [Theory]
    [MemberData(nameof(Ambientes))]
    public async Task T49A_FiltroComTipoErradoNoEndereco_Devolve400EmPortugues(string ambiente)
    {
        await using var factory = new TestApiFactory(database, environment: ambiente).EnsureTestDatabase();
        using var client = factory.CreateClient();

        await AssertIlegivel(await client.GetAsync("/api/entradas?ano=abc"));
        await AssertIlegivel(await client.GetAsync("/api/cofrinhos/1/saldo?data=ontem"));
    }

    private static async Task AssertIlegivel(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var corpo = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", corpo);
        Assert.DoesNotContain("Failed", corpo);
        var problem = JsonSerializer.Deserialize<JsonElement>(corpo);
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.Equal(ApiExceptionHandler.ValidationTitle, problem.GetProperty("title").GetString());
        Assert.Equal(ApiExceptionHandler.UnreadableRequestDetail, problem.GetProperty("detail").GetString());
    }
}
