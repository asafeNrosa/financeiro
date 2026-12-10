using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Entradas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Entradas;

/// <summary>
/// T-22: endpoints de entradas contra o banco <c>financeiro_test</c> (RF-09, RN-14, PA-06, B-03, B-08, D-29, D-30, C-14, C-15).
/// Entrada não tem carga inicial: cada teste começa sem entradas.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class EntradaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/entradas";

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

    // POST /entradas

    [Fact]
    public async Task T22_PostEntrada_Devolve201ComCentavosESemEspacos_EApareceNaLista()
    {
        var response = await _client.PostAsJsonAsync(
            Url, new EntradaRequest(new DateOnly(2027, 3, 5), TipoEntrada.SalarioFixo, 3456.78m, Pessoa.Ari, "  Salário de março  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var criada = await response.Content.ReadFromJsonAsync<EntradaResponse>();
        Assert.NotNull(criada);
        Assert.True(criada.Id > 0);
        Assert.Equal(
            new EntradaResponse(criada.Id, new DateOnly(2027, 3, 5), TipoEntrada.SalarioFixo, 3456.78m, Pessoa.Ari, "Salário de março"),
            criada);
        Assert.Equal([criada], await Listar());
    }

    /// <summary>RN-14: VR e VT pertencem à pessoa dona do benefício, que é a pessoa informada.</summary>
    [Theory]
    [InlineData(TipoEntrada.Vr, Pessoa.Asafe)]
    [InlineData(TipoEntrada.Vt, Pessoa.Ari)]
    public async Task T22_PostEntrada_VrEVt_PertencemAPessoaInformada(TipoEntrada tipo, Pessoa dona)
    {
        var criada = await Criar(new DateOnly(2027, 1, 30), tipo, 600m, dona);

        Assert.Equal(dona, criada.Pessoa);
        Assert.Equal([criada], await Listar($"?pessoa={(int)dona}"));
        Assert.Empty(await Listar($"?pessoa={(int)(dona == Pessoa.Ari ? Pessoa.Asafe : Pessoa.Ari)}"));
    }

    // Critério da T-22: valor zero retorna 400 (B-03).
    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    public async Task T22_PostEntrada_ComValorZeroOuNegativo_Devolve400ENaoGrava(double valor)
    {
        var response = await _client.PostAsJsonAsync(
            Url, new EntradaRequest(new DateOnly(2027, 3, 5), TipoEntrada.Outros, (decimal)valor, Pessoa.Ari, null));

        var problem = await AssertValidacao(response);
        Assert.Equal(["valor"], problem.Errors.Keys);
        Assert.Equal(["O valor deve ser maior que zero."], problem.Errors["valor"]);
        Assert.Empty(await Listar());
    }

    /// <summary>D-29: mais de 2 casas decimais é recusado, e não arredondado pelo banco.</summary>
    [Fact]
    public async Task T22_PostEntrada_ComMaisDeDuasCasasDecimais_Devolve400ENaoArredonda()
    {
        var response = await _client.PostAsJsonAsync(
            Url, new EntradaRequest(new DateOnly(2027, 3, 5), TipoEntrada.Outros, 10.005m, Pessoa.Ari, null));

        var problem = await AssertValidacao(response);
        Assert.Equal(["O valor deve ter no máximo 2 casas decimais."], problem.Errors["valor"]);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T22_PostEntrada_SemCamposObrigatorios_Devolve400ComOsQuatroCampos()
    {
        var response = await _client.PostAsJsonAsync(Url, new { descricao = "Sem nada" });

        Assert.Equal(["data", "pessoa", "tipo", "valor"], (await AssertValidacao(response)).Errors.Keys.Order());
        Assert.Empty(await Listar());
    }

    [Theory]
    [InlineData(0, 1, "tipo")]
    [InlineData(9, 1, "tipo")]
    [InlineData(1, 3, "pessoa")]
    public async Task T22_PostEntrada_ComTipoOuPessoaInexistente_Devolve400(int tipo, int pessoa, string campo)
    {
        var response = await _client.PostAsJsonAsync(Url, new { data = "2027-03-05", tipo, valor = 10m, pessoa });

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    [Fact]
    public async Task T22_PostEntrada_ComDescricaoDe201Caracteres_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(
            Url, new EntradaRequest(new DateOnly(2027, 3, 5), TipoEntrada.Outros, 10m, Pessoa.Ari, new string('a', 201)));

        Assert.Equal(["descricao"], (await AssertValidacao(response)).Errors.Keys);
    }

    // GET /entradas

    [Fact]
    public async Task T22_GetEntradas_SemNenhuma_Devolve200ComListaVazia()
    {
        var response = await _client.GetAsync($"{Url}?ano=2027&mes=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<List<EntradaResponse>>())!);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T22_GetEntradas_FiltraPorAnoMesEPessoa_EOrdenaPorDataEId()
    {
        var marcoAsafe = await Criar(new DateOnly(2027, 3, 20), TipoEntrada.Comissao, 300m, Pessoa.Asafe);
        var marcoAri2 = await Criar(new DateOnly(2027, 3, 5), TipoEntrada.Vr, 800m, Pessoa.Ari);
        var marcoAri1 = await Criar(new DateOnly(2027, 3, 1), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari);
        var marcoAri3 = await Criar(new DateOnly(2027, 3, 5), TipoEntrada.Vt, 200m, Pessoa.Ari);
        var fimDeMarco = await Criar(new DateOnly(2027, 3, 31), TipoEntrada.Outros, 1m, Pessoa.Ari);
        var abril = await Criar(new DateOnly(2027, 4, 1), TipoEntrada.Outros, 2m, Pessoa.Ari);
        var dezembro2028 = await Criar(new DateOnly(2028, 12, 31), TipoEntrada.SegundaParcela13, 1500m, Pessoa.Asafe);
        var janeiro2028 = await Criar(new DateOnly(2028, 1, 1), TipoEntrada.Outros, 3m, Pessoa.Ari);

        Assert.Equal([marcoAri1, marcoAri2, marcoAri3, marcoAsafe, fimDeMarco, abril, janeiro2028, dezembro2028], await Listar());
        Assert.Equal([marcoAri1, marcoAri2, marcoAri3, marcoAsafe, fimDeMarco], await Listar("?ano=2027&mes=3"));
        Assert.Equal([marcoAri1, marcoAri2, marcoAri3, fimDeMarco], await Listar("?ano=2027&mes=3&pessoa=1"));
        Assert.Equal([marcoAri1, marcoAri2, marcoAri3, marcoAsafe, fimDeMarco, abril], await Listar("?ano=2027"));
        Assert.Equal([janeiro2028, dezembro2028], await Listar("?ano=2028"));
        Assert.Equal([marcoAsafe, dezembro2028], await Listar("?pessoa=2"));
        Assert.Empty(await Listar("?ano=2029"));
    }

    [Theory]
    [InlineData("?mes=3", "ano")]
    [InlineData("?ano=2027&mes=0", "mes")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=0", "ano")]
    [InlineData("?ano=10000", "ano")]
    [InlineData("?pessoa=3", "pessoa")]
    public async Task T22_GetEntradas_ComFiltroInvalido_Devolve400(string query, string campo)
    {
        var response = await _client.GetAsync(Url + query);

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    // PUT /entradas/{id}

    [Fact]
    public async Task T22_PutEntrada_EditaTodosOsCampos_Devolve200()
    {
        var criada = await Criar(new DateOnly(2027, 3, 5), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari, "Salário");

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{criada.Id}", new EntradaRequest(new DateOnly(2027, 4, 10), TipoEntrada.Comissao, 450.75m, Pessoa.Asafe, "  "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var esperada = new EntradaResponse(criada.Id, new DateOnly(2027, 4, 10), TipoEntrada.Comissao, 450.75m, Pessoa.Asafe, null);
        Assert.Equal(esperada, await response.Content.ReadFromJsonAsync<EntradaResponse>());
        Assert.Equal([esperada], await Listar());
    }

    [Fact]
    public async Task T22_PutEntrada_MantemAOrigemDaImportacao()
    {
        int id;
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            var importada = Entrada.Criar(new DateOnly(2027, 1, 5), TipoEntrada.SalarioFixo, 100m, Pessoa.Ari, null, "planilha-ficticia:Entradas:2");
            context.Entradas.Add(importada);
            await context.SaveChangesAsync();
            id = importada.Id;
        }

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{id}", new EntradaRequest(new DateOnly(2027, 1, 6), TipoEntrada.SalarioFixo, 150m, Pessoa.Ari, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var leitura = database.CreateContext(TimeProvider.System);
        var gravada = await leitura.Entradas.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.Equal(150m, gravada.Valor);
        Assert.Equal("planilha-ficticia:Entradas:2", gravada.OrigemImportacao);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10.001)]
    public async Task T22_PutEntrada_ComValorInvalido_Devolve400ENaoAltera(double valor)
    {
        var criada = await Criar(new DateOnly(2027, 3, 5), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari);

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{criada.Id}", new EntradaRequest(new DateOnly(2027, 3, 6), TipoEntrada.Outros, (decimal)valor, Pessoa.Asafe, null));

        Assert.Equal(["valor"], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal([criada], await Listar());
    }

    [Fact]
    public async Task T22_PutEntrada_SemCamposObrigatorios_Devolve400()
    {
        var criada = await Criar(new DateOnly(2027, 3, 5), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari);

        var response = await _client.PutAsJsonAsync($"{Url}/{criada.Id}", new { });

        Assert.Equal(["data", "pessoa", "tipo", "valor"], (await AssertValidacao(response)).Errors.Keys.Order());
        Assert.Equal([criada], await Listar());
    }

    // DELETE /entradas/{id}

    [Fact]
    public async Task T22_DeleteEntrada_Devolve204ESomeDaLista()
    {
        var fica = await Criar(new DateOnly(2027, 3, 1), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari);
        var sai = await Criar(new DateOnly(2027, 3, 2), TipoEntrada.Vale, 500m, Pessoa.Asafe);

        var response = await _client.DeleteAsync($"{Url}/{sai.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([fica], await Listar());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/{sai.Id}")).StatusCode);
    }

    [Fact]
    public async Task T22_PutEDeleteEntradaInexistente_Devolvem404()
    {
        var editar = await _client.PutAsJsonAsync(
            $"{Url}/999999", new EntradaRequest(new DateOnly(2027, 3, 5), TipoEntrada.Outros, 10m, Pessoa.Ari, null));
        var excluir = await _client.DeleteAsync($"{Url}/999999");

        foreach (var response in new[] { editar, excluir })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.Equal(EntradaService.NaoEncontradaMessage, problem!.Detail);
        }
    }

    private async Task<List<EntradaResponse>> Listar(string query = "") =>
        (await _client.GetFromJsonAsync<List<EntradaResponse>>(Url + query))!;

    private async Task<EntradaResponse> Criar(DateOnly data, TipoEntrada tipo, decimal valor, Pessoa pessoa, string? descricao = null)
    {
        var response = await _client.PostAsJsonAsync(Url, new EntradaRequest(data, tipo, valor, pessoa, descricao));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EntradaResponse>())!;
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }
}
