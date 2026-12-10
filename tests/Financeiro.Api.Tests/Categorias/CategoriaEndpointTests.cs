using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Categorias;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Categorias;

/// <summary>
/// T-18: os 4 endpoints de categorias contra o banco <c>financeiro_test</c> (RF-01, B-05, D-25, C-14, C-15).
/// Cada teste começa com a carga inicial intacta e sem as categorias criadas por outros testes.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class CategoriaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/categorias";

    /// <summary>RF-01, na ordem da spec: os ids 1 a 13 (D-25).</summary>
    private static readonly string[] CargaInicial =
    [
        "Casa", "Veículos", "Financiamento", "Renegociações", "Previdência & Seguros", "Assinaturas", "Igreja",
        "Missões", "Lazer", "Presentes", "Extras", "Saúde", "Alimentação",
    ];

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

    [Fact]
    public async Task T18_GetCategorias_DevolveAs13DaCargaInicialOrdenadasPorNome()
    {
        var categorias = await Listar();

        Assert.Equal(13, categorias.Count);
        Assert.All(categorias, c => Assert.True(c.Ativa));
        for (var indice = 0; indice < CargaInicial.Length; indice++)
        {
            Assert.Contains(new CategoriaResponse(indice + 1, CargaInicial[indice], true), categorias);
        }

        Assert.Equal(
            ["Alimentação", "Assinaturas", "Casa", "Extras", "Financiamento", "Igreja", "Lazer", "Missões",
             "Presentes", "Previdência & Seguros", "Renegociações", "Saúde", "Veículos"],
            categorias.Select(c => c.Nome));
    }

    [Fact]
    public async Task T18_PostCategoria_Devolve201ESemEspacosDasPontas_EApareceNaLista()
    {
        var response = await _client.PostAsJsonAsync(Url, new CategoriaRequest("  Pets  "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var criada = await response.Content.ReadFromJsonAsync<CategoriaResponse>();
        Assert.NotNull(criada);
        Assert.Equal("Pets", criada.Nome);
        Assert.True(criada.Ativa);
        Assert.True(criada.Id > 13);
        Assert.Contains(criada, await Listar());
        Assert.Contains(criada, await Listar(ativas: true));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task T18_PostCategoria_SemNome_Devolve400ComOCampo(string? nome)
    {
        var response = await _client.PostAsJsonAsync(Url, new CategoriaRequest(nome));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("nome", problem.Errors.Keys);
    }

    [Theory]
    [InlineData("Casa")]
    [InlineData("  casa ")]
    [InlineData("CASA")]
    [InlineData("Veiculos")]
    [InlineData("saude")]
    public async Task T18_PostCategoria_NomeRepetido_Devolve422(string nome)
    {
        var response = await _client.PostAsJsonAsync(Url, new CategoriaRequest(nome));

        await AssertNomeRepetido(response);
        Assert.Equal(13, (await Listar()).Count);
    }

    [Fact]
    public async Task T18_PostCategoria_NomeDeCategoriaDesativada_Devolve422()
    {
        await Desativar(9);

        var response = await _client.PostAsJsonAsync(Url, new CategoriaRequest("Lazer"));

        await AssertNomeRepetido(response);
    }

    [Fact]
    public async Task T18_PutCategoria_Renomeia_Devolve200EMudaNaLista()
    {
        var criada = await Criar("Pets");

        var response = await _client.PutAsJsonAsync($"{Url}/{criada.Id}", new CategoriaRequest(" Animais "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new CategoriaResponse(criada.Id, "Animais", true), await response.Content.ReadFromJsonAsync<CategoriaResponse>());
        var categorias = await Listar();
        Assert.Contains(new CategoriaResponse(criada.Id, "Animais", true), categorias);
        Assert.DoesNotContain(categorias, c => c.Nome == "Pets");
    }

    [Fact]
    public async Task T18_PutCategoria_ParaOProprioNomeComOutraCaixa_Devolve200()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new CategoriaRequest("CASA"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(new CategoriaResponse(1, "CASA", true), await Listar());
    }

    [Theory]
    [InlineData("Saúde")]
    [InlineData("veiculos")]
    public async Task T18_PutCategoria_ParaNomeDeOutra_Devolve422EMantemONome(string nome)
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new CategoriaRequest(nome));

        await AssertNomeRepetido(response);
        Assert.Contains(new CategoriaResponse(1, "Casa", true), await Listar());
    }

    [Fact]
    public async Task T18_PutCategoria_SemNome_Devolve400()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new CategoriaRequest(" "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task T18_PutCategoria_Inexistente_Devolve404()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/999999", new CategoriaRequest("Pets"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task T18_PostDesativar_Devolve204ERepetirTambem204()
    {
        var primeira = await _client.PostAsync($"{Url}/7/desativar", null);
        var segunda = await _client.PostAsync($"{Url}/7/desativar", null);

        Assert.Equal(HttpStatusCode.NoContent, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, segunda.StatusCode);
        Assert.Contains(new CategoriaResponse(7, "Igreja", false), await Listar());
    }

    [Fact]
    public async Task T18_PostDesativar_Inexistente_Devolve404()
    {
        var response = await _client.PostAsync($"{Url}/999999/desativar", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task T18_CategoriaDesativada_NaoApareceEmAtivasTrue_MasApareceNaListaCompleta()
    {
        var criada = await Criar("Pets");

        await Desativar(criada.Id);
        await Desativar(2);

        // 13 da carga + Pets, menos as 2 desativadas.
        var ativas = await Listar(ativas: true);
        Assert.Equal(12, ativas.Count);
        Assert.DoesNotContain(ativas, c => c.Id == criada.Id || c.Id == 2);
        Assert.All(ativas, c => Assert.True(c.Ativa));

        var todas = await Listar();
        Assert.Contains(new CategoriaResponse(criada.Id, "Pets", false), todas);
        Assert.Contains(new CategoriaResponse(2, "Veículos", false), todas);
    }

    [Fact]
    public async Task T18_CategoriaDesativada_PreservaOHistoricoDeLancamentos()
    {
        var criada = await Criar("Pets");
        var saida = Saida.Criar(new DateOnly(2027, 4, 10), criada.Id, "Ração fictícia", 89.90m, FormaPagamento.Pix);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISaidaRepository>().AddAsync(saida);
        }

        await Desativar(criada.Id);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var lida = await scope.ServiceProvider.GetRequiredService<ISaidaRepository>().GetByIdAsync(saida.Id);
            Assert.NotNull(lida);
            Assert.Equal(criada.Id, lida.CategoriaId);
            Assert.Equal(89.90m, lida.Valor);
            Assert.Equal("Ração fictícia", lida.Descricao);
        }

        Assert.Contains(new CategoriaResponse(criada.Id, "Pets", false), await Listar());
    }

    [Fact]
    public async Task T18_ResetDaFabrica_MantemAs13CategoriasComOsValoresDaCarga()
    {
        await Criar("Pets");
        await Desativar(3);
        var renomear = await _client.PutAsJsonAsync($"{Url}/1", new CategoriaRequest("Moradia"));
        Assert.Equal(HttpStatusCode.OK, renomear.StatusCode);

        await database.ResetAsync();

        var categorias = await Listar();
        Assert.Equal(13, categorias.Count);
        for (var indice = 0; indice < CargaInicial.Length; indice++)
        {
            Assert.Contains(new CategoriaResponse(indice + 1, CargaInicial[indice], true), categorias);
        }
    }

    [Theory]
    [InlineData("Veiculos")]
    [InlineData("SAÚDE")]
    public async Task T18_IndiceUnicoDoBanco_SemAChecagemPrevia_Devolve422EnaoErro500(string nome)
    {
        // Simula duas gravações ao mesmo tempo: a checagem do serviço não vê o nome, e quem barra é o índice único.
        await using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.SemChecagemPreviaDeNome()));
        using var client = factory.CreateClient();

        var criar = await client.PostAsJsonAsync(Url, new CategoriaRequest(nome));
        var pets = await Criar("Pets");
        var renomear = await client.PutAsJsonAsync($"{Url}/{pets.Id}", new CategoriaRequest(nome));

        await AssertNomeRepetido(criar);
        await AssertNomeRepetido(renomear);
        Assert.Contains(new CategoriaResponse(pets.Id, "Pets", true), await Listar());
    }

    private async Task<List<CategoriaResponse>> Listar(bool ativas = false)
    {
        var categorias = await _client.GetFromJsonAsync<List<CategoriaResponse>>(ativas ? $"{Url}?ativas=true" : Url);
        return categorias!;
    }

    private async Task<CategoriaResponse> Criar(string nome)
    {
        var response = await _client.PostAsJsonAsync(Url, new CategoriaRequest(nome));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CategoriaResponse>())!;
    }

    private async Task Desativar(int id)
    {
        var response = await _client.PostAsync($"{Url}/{id}/desativar", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task AssertNomeRepetido(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(CategoriaService.NomeRepetidoMessage, problem.Detail);
    }
}

/// <summary>Troca o repositório de categorias por um que nunca acha nome repetido antes de gravar.</summary>
internal static class SemChecagemPreviaExtensions
{
    public static IServiceCollection SemChecagemPreviaDeNome(this IServiceCollection services)
    {
        var original = services.Single(d => d.ServiceType == typeof(ICategoriaRepository));
        services.Remove(original);
        services.AddScoped<ICategoriaRepository>(provider => new SemChecagemPrevia(
            (ICategoriaRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!)));
        return services;
    }

    private sealed class SemChecagemPrevia(ICategoriaRepository inner) : ICategoriaRepository
    {
        public Task<IReadOnlyList<Categoria>> ListAsync(bool somenteAtivas, CancellationToken cancellationToken = default) =>
            inner.ListAsync(somenteAtivas, cancellationToken);

        public Task<Categoria?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            inner.GetByIdAsync(id, cancellationToken);

        public Task<bool> NameExistsAsync(string nome, int? exceptId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AddAsync(Categoria entity, CancellationToken cancellationToken = default) =>
            inner.AddAsync(entity, cancellationToken);

        public Task UpdateAsync(Categoria entity, CancellationToken cancellationToken = default) =>
            inner.UpdateAsync(entity, cancellationToken);
    }
}
