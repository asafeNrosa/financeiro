using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Cofrinhos;

/// <summary>
/// T-20: endpoints de cofrinhos contra o banco <c>financeiro_test</c> (RF-03, RN-06, RN-07, B-04, CA-11, D-27, C-14, C-15).
/// Cada teste começa com os 8 cofrinhos da carga intactos e sem lançamentos. Depósitos e saídas são gravados
/// direto pelo contexto, porque o endpoint de depósito é da T-27.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class CofrinhoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/cofrinhos";
    private const int CategoriaCasa = 1;

    /// <summary>RF-03, na ordem da spec: os ids 1 a 8 (D-27).</summary>
    private static readonly CofrinhoResponse[] CargaInicial =
    [
        new(1, "Cofrinho Ari - Dia a dia", TitularCofrinho.Ari, null, 0m, 0m, true),
        new(2, "Cofrinho Ari - Cartão", TitularCofrinho.Ari, null, 0m, 0m, true),
        new(3, "Cofrinho Ari - Guardado", TitularCofrinho.Ari, null, 0m, 0m, true),
        new(4, "Cofrinho Asafe - Carro", TitularCofrinho.Asafe, null, 0m, 0m, true),
        new(5, "Cofrinho Asafe - Escondido", TitularCofrinho.Asafe, null, 0m, 0m, true),
        new(6, "Compartilhado 1", TitularCofrinho.Compartilhado, null, 0m, 0m, true),
        new(7, "Cofrinho Nubank", TitularCofrinho.Asafe, null, 0m, 0m, true),
        new(8, "Cofrinho Compartilhado 2", TitularCofrinho.Compartilhado, null, 0m, 0m, true),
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
    public async Task T20_GetCofrinhos_DevolveOs8DaCargaInicialOrdenadosPorNome()
    {
        var cofrinhos = await Listar();

        Assert.Equal(CargaInicial.OrderBy(c => c.Id), cofrinhos.OrderBy(c => c.Id));
        Assert.Equal(
            ["Cofrinho Ari - Cartão", "Cofrinho Ari - Dia a dia", "Cofrinho Ari - Guardado", "Cofrinho Asafe - Carro", "Cofrinho Asafe - Escondido",
             "Cofrinho Compartilhado 2", "Cofrinho Nubank", "Compartilhado 1"],
            cofrinhos.Select(c => c.Nome));
    }

    [Fact]
    public async Task T20_PostCofrinho_Devolve201ComCentavosESemEspacos_EApareceNaLista()
    {
        var response = await _client.PostAsJsonAsync(
            Url, new CriarCofrinhoRequest("  Viagem  ", TitularCofrinho.Compartilhado, " Férias ", 1234.56m, 0.01m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var criado = await response.Content.ReadFromJsonAsync<CofrinhoResponse>();
        Assert.NotNull(criado);
        Assert.True(criado.Id > 8);
        Assert.Equal(
            new CofrinhoResponse(criado.Id, "Viagem", TitularCofrinho.Compartilhado, "Férias", 1234.56m, 0.01m, true),
            criado);
        Assert.Contains(criado, await Listar());
    }

    [Fact]
    public async Task T20_PostCofrinho_SemTitularSaldoInicialEMeta_Devolve400ComOsTresCampos()
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCofrinhoRequest("Viagem", null, null, null, null));

        var problem = await AssertValidacao(response);
        Assert.Equal(["meta", "saldoInicial", "titular"], problem.Errors.Keys.Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task T20_PostCofrinho_SemNome_Devolve400(string? nome)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCofrinhoRequest(nome, TitularCofrinho.Ari, null, 0m, 0m));

        Assert.Contains("nome", (await AssertValidacao(response)).Errors.Keys);
    }

    [Theory]
    [InlineData(-0.01, 0, "saldoInicial")]
    [InlineData(0, -1, "meta")]
    public async Task T20_PostCofrinho_SaldoInicialOuMetaNegativo_Devolve400(double saldoInicial, double meta, string campo)
    {
        var response = await _client.PostAsJsonAsync(
            Url, new CriarCofrinhoRequest("Viagem", TitularCofrinho.Ari, null, (decimal)saldoInicial, (decimal)meta));

        Assert.Contains(campo, (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal(8, (await Listar()).Count);
    }

    [Fact]
    public async Task T20_PostCofrinho_TitularInexistente_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(Url, new { nome = "Viagem", titular = 99, saldoInicial = 0m, meta = 0m });

        Assert.Contains("titular", (await AssertValidacao(response)).Errors.Keys);
    }

    [Theory]
    [InlineData("Cofrinho Ari - Cartao")]
    [InlineData("  cofrinho ari - dia a dia ")]
    [InlineData("COFRINHO NUBANK")]
    public async Task T20_PostCofrinho_NomeRepetido_Devolve422(string nome)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCofrinhoRequest(nome, TitularCofrinho.Ari, null, 0m, 0m));

        await AssertRegra(response, CofrinhoService.NomeRepetidoMessage);
        Assert.Equal(8, (await Listar()).Count);
    }

    [Fact]
    public async Task T20_PutCofrinho_RenomeiaCofrinhoInicial_Devolve200EMudaNaLista()
    {
        var response = await _client.PutAsJsonAsync(
            $"{Url}/7", new EditarCofrinhoRequest(" Asafe - Nubank ", TitularCofrinho.Compartilhado, "Reserva", 5000m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var esperado = new CofrinhoResponse(7, "Asafe - Nubank", TitularCofrinho.Compartilhado, "Reserva", 0m, 5000m, true);
        Assert.Equal(esperado, await response.Content.ReadFromJsonAsync<CofrinhoResponse>());
        Assert.Contains(esperado, await Listar());
    }

    [Fact]
    public async Task T20_PutCofrinho_NaoMudaOSaldoInicial()
    {
        var criado = await Criar("Viagem", saldoInicial: 300m);

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{criado.Id}", new EditarCofrinhoRequest("Viagem 2028", TitularCofrinho.Ari, null, 900m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(300m, (await response.Content.ReadFromJsonAsync<CofrinhoResponse>())!.SaldoInicial);
    }

    [Theory]
    [InlineData("Cofrinho Ari - Guardado")]
    [InlineData("cofrinho asafe - escondido")]
    public async Task T20_PutCofrinho_ParaNomeDeOutro_Devolve422EMantemONome(string nome)
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new EditarCofrinhoRequest(nome, TitularCofrinho.Ari, null, 0m));

        await AssertRegra(response, CofrinhoService.NomeRepetidoMessage);
        Assert.Contains(CargaInicial[0], await Listar());
    }

    [Fact]
    public async Task T20_PutCofrinho_SemTitularEMeta_Devolve400()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new EditarCofrinhoRequest("Cofrinho Ari - Dia a dia", null, null, null));

        Assert.Equal(["meta", "titular"], (await AssertValidacao(response)).Errors.Keys.Order());
    }

    [Fact]
    public async Task T20_PutCofrinho_Desativado_Devolve200EContinuaDesativado()
    {
        await Desativar(3);

        var response = await _client.PutAsJsonAsync($"{Url}/3", new EditarCofrinhoRequest("Ari - Reserva", TitularCofrinho.Ari, null, 100m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(new CofrinhoResponse(3, "Ari - Reserva", TitularCofrinho.Ari, null, 0m, 100m, false), await Listar());
    }

    [Fact]
    public async Task T20_PutCofrinho_TrocarTitularComLancamentos_Devolve422_MasMesmoTitularEhAceito()
    {
        await GravarDeposito(4, new DateOnly(2027, 1, 5), 10m, Pessoa.Asafe);

        var trocar = await _client.PutAsJsonAsync($"{Url}/4", new EditarCofrinhoRequest("Cofrinho Asafe - Carro", TitularCofrinho.Ari, null, 0m));
        var manter = await _client.PutAsJsonAsync($"{Url}/4", new EditarCofrinhoRequest("Asafe - Moto", TitularCofrinho.Asafe, null, 800m));

        await AssertRegra(trocar, CofrinhoService.TitularComLancamentosMessage);
        Assert.Equal(HttpStatusCode.OK, manter.StatusCode);
        Assert.Contains(new CofrinhoResponse(4, "Asafe - Moto", TitularCofrinho.Asafe, null, 0m, 800m, true), await Listar());
    }

    [Fact]
    public async Task T20_PutCofrinho_TrocarTitularSemLancamentos_Devolve200()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/6", new EditarCofrinhoRequest("Compartilhado 1", TitularCofrinho.Ari, null, 0m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(new CofrinhoResponse(6, "Compartilhado 1", TitularCofrinho.Ari, null, 0m, 0m, true), await Listar());
    }

    [Fact]
    public async Task T20_PostDesativar_Devolve204ERepetirTambem204()
    {
        var primeira = await _client.PostAsync($"{Url}/2/desativar", null);
        var segunda = await _client.PostAsync($"{Url}/2/desativar", null);

        Assert.Equal(HttpStatusCode.NoContent, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, segunda.StatusCode);
        Assert.Contains(CargaInicial[1] with { Ativo = false }, await Listar());
    }

    [Fact]
    public async Task T20_IdInexistente_Devolve404EmTodosOsEndpoints()
    {
        var editar = await _client.PutAsJsonAsync($"{Url}/999999", new EditarCofrinhoRequest("X", TitularCofrinho.Ari, null, 0m));
        var desativar = await _client.PostAsync($"{Url}/999999/desativar", null);
        var excluir = await _client.DeleteAsync($"{Url}/999999");
        var saldo = await _client.GetAsync($"{Url}/999999/saldo?data=2027-12-31");

        Assert.All([editar, desativar, excluir, saldo], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task CA11_CofrinhoComSaldoDe10Reais_NaoEhExcluido_EOfereceDesativar()
    {
        var criado = await Criar("Viagem", saldoInicial: 10m);

        var excluir = await _client.DeleteAsync($"{Url}/{criado.Id}");

        var problem = await AssertRegra(excluir, CofrinhoService.ExcluirComSaldoMessage);
        Assert.Contains("desativá-lo", problem.Detail);
        Assert.Contains(criado, await Listar());

        // A alternativa oferecida funciona.
        await Desativar(criado.Id);
        Assert.Contains(criado with { Ativo = false }, await Listar());
    }

    [Fact]
    public async Task CA11_CofrinhoComSaldoDe10ReaisVindoDeDeposito_NaoEhExcluido_EOfereceDesativar()
    {
        await GravarDeposito(3, new DateOnly(2027, 2, 1), 10m, Pessoa.Ari);

        var excluir = await _client.DeleteAsync($"{Url}/3");

        var problem = await AssertRegra(excluir, CofrinhoService.ExcluirComLancamentosMessage);
        Assert.Contains("desativá-lo", problem.Detail);
        Assert.Contains(CargaInicial[2], await Listar());
    }

    [Fact]
    public async Task T20_DeleteCofrinho_ComSaidaPagaComEleESaldoZero_Devolve422()
    {
        var criado = await Criar("Viagem", saldoInicial: 50m);
        await GravarSaidaComCofrinho(criado.Id, new DateOnly(2027, 3, 1), 50m);

        var excluir = await _client.DeleteAsync($"{Url}/{criado.Id}");

        await AssertRegra(excluir, CofrinhoService.ExcluirComLancamentosMessage);
        Assert.Contains(criado, await Listar());
    }

    [Fact]
    public async Task T20_DeleteCofrinho_SemSaldoESemLancamentos_Devolve204ESomeDaLista()
    {
        var criado = await Criar("Viagem");

        var excluirCriado = await _client.DeleteAsync($"{Url}/{criado.Id}");
        var excluirDaCarga = await _client.DeleteAsync($"{Url}/8");

        Assert.Equal(HttpStatusCode.NoContent, excluirCriado.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, excluirDaCarga.StatusCode);
        var cofrinhos = await Listar();
        Assert.DoesNotContain(cofrinhos, c => c.Id == criado.Id || c.Id == 8);
        Assert.Equal(7, cofrinhos.Count);
    }

    [Fact]
    public async Task T20_DeleteCofrinho_ChaveEstrangeiraDoBanco_SemChecagemPrevia_Devolve422EnaoErro500()
    {
        // Simula um lançamento gravado ao mesmo tempo: a checagem do serviço não vê nada, e quem barra é a chave estrangeira.
        await GravarDeposito(5, new DateOnly(2027, 1, 20), 25m, Pessoa.Asafe);
        await GravarSaidaComCofrinho(1, new DateOnly(2027, 1, 21), 15m);
        await using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.SemLancamentosNaChecagemPrevia()));
        using var client = factory.CreateClient();

        var comDeposito = await client.DeleteAsync($"{Url}/5");
        var comSaida = await client.DeleteAsync($"{Url}/1");

        await AssertRegra(comDeposito, CofrinhoService.ExcluirComLancamentosMessage);
        await AssertRegra(comSaida, CofrinhoService.ExcluirComLancamentosMessage);
        Assert.Equal(8, (await Listar()).Count);
    }

    [Theory]
    [InlineData("Cofrinho Ari - Cartao")]
    [InlineData("COFRINHO NUBANK")]
    public async Task T20_IndiceUnicoDoBanco_SemAChecagemPrevia_Devolve422EnaoErro500(string nome)
    {
        await using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.SemChecagemPreviaDeNomeDeCofrinho()));
        using var client = factory.CreateClient();

        var criar = await client.PostAsJsonAsync(Url, new CriarCofrinhoRequest(nome, TitularCofrinho.Ari, null, 0m, 0m));
        var editar = await client.PutAsJsonAsync($"{Url}/1", new EditarCofrinhoRequest(nome, TitularCofrinho.Ari, null, 0m));

        await AssertRegra(criar, CofrinhoService.NomeRepetidoMessage);
        await AssertRegra(editar, CofrinhoService.NomeRepetidoMessage);
        Assert.Contains(CargaInicial[0], await Listar());
    }

    [Fact]
    public async Task T20_GetSaldo_DevolveSaldoEPercentualDaMeta_AteADataInclusive()
    {
        var criado = await Criar("Viagem", saldoInicial: 100m, meta: 400m);
        await GravarDeposito(criado.Id, new DateOnly(2027, 1, 10), 150m, Pessoa.Ari);
        await GravarSaidaComCofrinho(criado.Id, new DateOnly(2027, 2, 28), 100m);
        await GravarDeposito(criado.Id, new DateOnly(2028, 3, 1), 50m, Pessoa.Ari);
        await GravarDeposito(3, new DateOnly(2027, 1, 10), 999m, Pessoa.Ari); // outro cofrinho não entra

        var fevereiro = await _client.GetFromJsonAsync<SaldoCofrinhoResponse>($"{Url}/{criado.Id}/saldo?data=2027-02-28");
        var anoSeguinte = await _client.GetFromJsonAsync<SaldoCofrinhoResponse>($"{Url}/{criado.Id}/saldo?data=2028-12-31");

        // RN-06: 100 + 150 − 100 = 150; RN-07: 150 ÷ 400 = 0,375. Depois: 150 + 50 = 200 → 0,5.
        Assert.Equal(new SaldoCofrinhoResponse(criado.Id, new DateOnly(2027, 2, 28), 150m, 0.375m), fevereiro);
        Assert.Equal(new SaldoCofrinhoResponse(criado.Id, new DateOnly(2028, 12, 31), 200m, 0.5m), anoSeguinte);
    }

    [Fact]
    public async Task T20_GetSaldo_MetaZero_PercentualZero()
    {
        await GravarDeposito(2, new DateOnly(2027, 1, 10), 80.25m, Pessoa.Ari);

        var saldo = await _client.GetFromJsonAsync<SaldoCofrinhoResponse>($"{Url}/2/saldo?data=2027-12-31");

        Assert.Equal(new SaldoCofrinhoResponse(2, new DateOnly(2027, 12, 31), 80.25m, 0m), saldo);
    }

    [Fact]
    public async Task T20_GetSaldo_SemData_Devolve400()
    {
        var response = await _client.GetAsync($"{Url}/1/saldo");

        Assert.Contains("data", (await AssertValidacao(response)).Errors.Keys);
    }

    [Fact]
    public async Task T20_ResetDaFabrica_MantemOs8CofrinhosComOsValoresDaCarga()
    {
        await Criar("Viagem");
        await Desativar(1);
        var editar = await _client.PutAsJsonAsync($"{Url}/7", new EditarCofrinhoRequest("Outro", TitularCofrinho.Compartilhado, "X", 9m));
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/8")).StatusCode);
        await GravarDeposito(2, new DateOnly(2027, 1, 10), 5m, Pessoa.Ari);

        await database.ResetAsync();

        Assert.Equal(CargaInicial.OrderBy(c => c.Id), (await Listar()).OrderBy(c => c.Id));
        var saldo = await _client.GetFromJsonAsync<SaldoCofrinhoResponse>($"{Url}/2/saldo?data=2027-12-31");
        Assert.Equal(0m, saldo!.Saldo);
    }

    private async Task<List<CofrinhoResponse>> Listar() =>
        (await _client.GetFromJsonAsync<List<CofrinhoResponse>>(Url))!;

    private async Task<CofrinhoResponse> Criar(string nome, decimal saldoInicial = 0m, decimal meta = 0m)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCofrinhoRequest(nome, TitularCofrinho.Ari, null, saldoInicial, meta));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CofrinhoResponse>())!;
    }

    private async Task Desativar(int id)
    {
        var response = await _client.PostAsync($"{Url}/{id}/desativar", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task GravarDeposito(int cofrinhoId, DateOnly data, decimal valor, Pessoa contaOrigem)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.DepositosCofrinho.Add(DepositoCofrinho.Criar(data, valor, cofrinhoId, contaOrigem));
        await context.SaveChangesAsync();
    }

    private async Task GravarSaidaComCofrinho(int cofrinhoId, DateOnly data, decimal valor)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Saidas.Add(Saida.Criar(data, CategoriaCasa, "Saída fictícia", valor, FormaPagamento.Cofrinho, Pessoa.Ari, cofrinhoId: cofrinhoId));
        await context.SaveChangesAsync();
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }

    private static async Task<ProblemDetails> AssertRegra(HttpResponseMessage response, string detail)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(detail, problem.Detail);
        return problem;
    }
}

/// <summary>Trocas do repositório de cofrinhos para simular gravações simultâneas (só a checagem prévia muda).</summary>
internal static class CofrinhoRepositoryFakesExtensions
{
    public static IServiceCollection SemLancamentosNaChecagemPrevia(this IServiceCollection services) =>
        Decorar(services, inner => new Decorador(inner, ignorarLancamentos: true, ignorarNome: false));

    public static IServiceCollection SemChecagemPreviaDeNomeDeCofrinho(this IServiceCollection services) =>
        Decorar(services, inner => new Decorador(inner, ignorarLancamentos: false, ignorarNome: true));

    private static IServiceCollection Decorar(IServiceCollection services, Func<ICofrinhoRepository, ICofrinhoRepository> decorar)
    {
        var original = services.Single(d => d.ServiceType == typeof(ICofrinhoRepository));
        services.Remove(original);
        services.AddScoped<ICofrinhoRepository>(provider =>
            decorar((ICofrinhoRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!)));
        return services;
    }

    private sealed class Decorador(ICofrinhoRepository inner, bool ignorarLancamentos, bool ignorarNome) : ICofrinhoRepository
    {
        public Task<IReadOnlyList<Cofrinho>> ListAsync(CancellationToken cancellationToken = default) =>
            inner.ListAsync(cancellationToken);

        public Task AddAsync(Cofrinho entity, CancellationToken cancellationToken = default) =>
            inner.AddAsync(entity, cancellationToken);

        public Task<Cofrinho?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            inner.GetByIdAsync(id, cancellationToken);

        public Task<bool> NameExistsAsync(string nome, int? exceptId, CancellationToken cancellationToken = default) =>
            ignorarNome ? Task.FromResult(false) : inner.NameExistsAsync(nome, exceptId, cancellationToken);

        public Task UpdateAsync(Cofrinho entity, CancellationToken cancellationToken = default) =>
            inner.UpdateAsync(entity, cancellationToken);

        public Task DeleteAsync(Cofrinho entity, CancellationToken cancellationToken = default) =>
            inner.DeleteAsync(entity, cancellationToken);

        public async Task<IReadOnlyList<DepositoCofrinho>> ListDepositosAsync(int cofrinhoId, CancellationToken cancellationToken = default) =>
            ignorarLancamentos ? [] : await inner.ListDepositosAsync(cofrinhoId, cancellationToken);

        public async Task<IReadOnlyList<Saida>> ListSaidasAsync(int cofrinhoId, CancellationToken cancellationToken = default) =>
            ignorarLancamentos ? [] : await inner.ListSaidasAsync(cofrinhoId, cancellationToken);
    }
}
