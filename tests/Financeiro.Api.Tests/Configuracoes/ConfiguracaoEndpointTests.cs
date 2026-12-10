using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Categorias;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Configuracoes;

/// <summary>
/// T-19: <c>GET/PUT /api/configuracao</c> contra o banco <c>financeiro_test</c> (RF-04, RN-21, D-26, C-14, C-15).
/// Cada teste começa sem configuração e com as 13 categorias da carga.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class ConfiguracaoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/configuracao";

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
    public async Task T19_GetConfiguracao_AindaNaoInformada_Devolve404()
    {
        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(ConfiguracaoService.NaoInformadaMessage, problem!.Detail);
    }

    [Fact]
    public async Task T19_PrimeiroPut_Devolve200EOGetDevolveOsCentavos()
    {
        var response = await _client.PutAsJsonAsync(Url, new ConfiguracaoRequest(2027, 1234.56m, 0.01m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var esperada = new ConfiguracaoResponse(2027, 1234.56m, 0.01m);
        Assert.Equal(esperada, await response.Content.ReadFromJsonAsync<ConfiguracaoResponse>());
        Assert.Equal(esperada, await _client.GetFromJsonAsync<ConfiguracaoResponse>(Url));
    }

    [Fact]
    public async Task T19_PrimeiroPut_GravaCriadoEmNaLinhaUnica()
    {
        await Informar(2031, 10m, 20m);

        await using var scope = _factory.Services.CreateAsyncScope();
        var configuracao = await scope.ServiceProvider.GetRequiredService<IConfiguracaoRepository>().GetAsync();
        Assert.NotNull(configuracao);
        Assert.Equal(Configuracao.IdUnico, configuracao.Id);
        Assert.NotEqual(default, configuracao.CriadoEm);
    }

    [Theory]
    [InlineData(2028)]
    [InlineData(2026)]
    public async Task RN21_SegundoPut_EmAnoDiferenteDoInicial_Devolve422EMantemAConfiguracao(int outroAno)
    {
        await Informar(2027, 1000m, 2000m);

        var response = await _client.PutAsJsonAsync(Url, new ConfiguracaoRequest(outroAno, 5000m, 6000m));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("ano inicial (2027)", problem.Detail);
        Assert.Equal(new ConfiguracaoResponse(2027, 1000m, 2000m), await _client.GetFromJsonAsync<ConfiguracaoResponse>(Url));
    }

    [Fact]
    public async Task T19_SegundoPut_NoProprioAnoInicial_CorrigeOsSaldos()
    {
        await Informar(2027, 1000m, 2000m);

        var response = await _client.PutAsJsonAsync(Url, new ConfiguracaoRequest(2027, 999.99m, 0m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new ConfiguracaoResponse(2027, 999.99m, 0m), await _client.GetFromJsonAsync<ConfiguracaoResponse>(Url));
    }

    [Fact]
    public async Task T19_Put_SemOsCampos_Devolve400ComOsTresCampos()
    {
        var response = await _client.PutAsJsonAsync(Url, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(
            ["anoInicial", "saldoInicialContaAri", "saldoInicialContaAsafe"],
            problem.Errors.Keys.Order());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Url)).StatusCode);
    }

    [Theory]
    [InlineData(2027, -0.01, 0, "saldoInicialContaAri")]
    [InlineData(2027, 0, -1, "saldoInicialContaAsafe")]
    [InlineData(0, 10, 10, "anoInicial")]
    public async Task T19_Put_ValorInvalido_Devolve400ComOCampo(int ano, decimal ari, decimal asafe, string campo)
    {
        var response = await _client.PutAsJsonAsync(Url, new ConfiguracaoRequest(ano, ari, asafe));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(campo, problem!.Errors.Keys);
    }

    [Fact]
    public async Task T19_PrimeirosPutsAoMesmoTempo_OSegundoDevolve422EnaoErro500()
    {
        // Simula a corrida: o serviço não vê a configuração já gravada, e quem barra é a chave primária.
        await Informar(2027, 1000m, 2000m);
        await using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.SemConfiguracaoGravadaNaLeitura()));
        using var client = factory.CreateClient();

        var response = await client.PutAsJsonAsync(Url, new ConfiguracaoRequest(2027, 1m, 1m));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(ConfiguracaoService.GravacaoSimultaneaMessage, problem!.Detail);
        Assert.Equal(new ConfiguracaoResponse(2027, 1000m, 2000m), await _client.GetFromJsonAsync<ConfiguracaoResponse>(Url));
    }

    [Fact]
    public async Task T19_ResetDaFabrica_LimpaAConfiguracaoEMantemAsCategorias()
    {
        await Informar(2027, 1000m, 2000m);

        await database.ResetAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(Url)).StatusCode);
        var categorias = await _client.GetFromJsonAsync<List<CategoriaResponse>>("/api/categorias");
        Assert.Equal(13, categorias!.Count);
    }

    private async Task Informar(int ano, decimal ari, decimal asafe)
    {
        var response = await _client.PutAsJsonAsync(Url, new ConfiguracaoRequest(ano, ari, asafe));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

/// <summary>Troca o repositório por um que nunca acha a configuração ao ler, para simular dois primeiros envios juntos.</summary>
internal static class SemConfiguracaoGravadaNaLeituraExtensions
{
    public static IServiceCollection SemConfiguracaoGravadaNaLeitura(this IServiceCollection services)
    {
        var original = services.Single(d => d.ServiceType == typeof(IConfiguracaoRepository));
        services.Remove(original);
        services.AddScoped<IConfiguracaoRepository>(provider => new SemLeitura(
            (IConfiguracaoRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!)));
        return services;
    }

    private sealed class SemLeitura(IConfiguracaoRepository inner) : IConfiguracaoRepository
    {
        public Task<Configuracao?> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<Configuracao?>(null);

        public Task AddAsync(Configuracao entity, CancellationToken cancellationToken = default) =>
            inner.AddAsync(entity, cancellationToken);

        public Task UpdateAsync(Configuracao entity, CancellationToken cancellationToken = default) =>
            inner.UpdateAsync(entity, cancellationToken);
    }
}
