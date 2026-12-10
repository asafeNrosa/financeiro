using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Cartoes;

/// <summary>
/// T-21: endpoints de cartões contra o banco <c>financeiro_test</c> (RF-05, H-15, RN-08, B-13, D-09, D-28, C-14, C-15).
/// Cartão não tem carga inicial: cada teste começa sem cartões. Compras e séries são gravadas direto pelo contexto,
/// porque os endpoints de saída são de outras tarefas.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class CartaoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/cartoes";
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

    // Critério da T-21: dia 0 ou 32 é recusado com 400.
    [Theory]
    [InlineData(0, 17, "diaFechamento")]
    [InlineData(32, 17, "diaFechamento")]
    [InlineData(10, 0, "diaVencimento")]
    [InlineData(10, 32, "diaVencimento")]
    public async Task T21_PostCartao_ComDia0Ou32_Devolve400ENaoGrava(int fechamento, int vencimento, string campo)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest("Nubank", Pessoa.Ari, fechamento, vencimento));

        var problem = await AssertValidacao(response);
        Assert.Equal([campo], problem.Errors.Keys);
        Assert.Equal(["O dia deve estar entre 1 e 31."], problem.Errors[campo]);
        Assert.Empty(await Listar());
    }

    // Critério da T-21: cartão sem dias é aceito (compatibilidade, RN-08 e D-10).
    [Fact]
    public async Task T21_PostCartao_SemDias_Devolve201NoModoDeCompatibilidade()
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest("Inter", Pessoa.Asafe, null, null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var criado = await response.Content.ReadFromJsonAsync<CartaoResponse>();
        Assert.NotNull(criado);
        Assert.True(criado.Id > 0);
        Assert.Equal(new CartaoResponse(criado.Id, "Inter", Pessoa.Asafe, null, null, true), criado);
        Assert.Equal([criado], await Listar());
    }

    [Theory]
    [InlineData(1, 31)]
    [InlineData(31, 1)]
    [InlineData(10, 17)]
    public async Task T21_PostCartao_ComDiasDe1A31_Devolve201SemEspacosNoNome(int fechamento, int vencimento)
    {
        var criado = await Criar("  Nubank  ", Pessoa.Ari, fechamento, vencimento);

        Assert.Equal(new CartaoResponse(criado.Id, "Nubank", Pessoa.Ari, fechamento, vencimento, true), criado);
        Assert.Contains(criado, await Listar());
    }

    [Fact]
    public async Task T21_GetCartoes_DevolveTodosOrdenadosPorNome()
    {
        var nubankAsafe = await Criar("Nubank", Pessoa.Asafe, null, null);
        var inter = await Criar("Inter", Pessoa.Ari, 3, 10);
        var nubankAri = await Criar("Nubank", Pessoa.Ari, 25, 5);

        Assert.Equal([inter, nubankAsafe, nubankAri], await Listar());
    }

    [Theory]
    [InlineData(10, null, "diaVencimento")]
    [InlineData(null, 17, "diaFechamento")]
    public async Task T21_PostCartao_ComSoUmDosDias_Devolve400(int? fechamento, int? vencimento, string campo)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest("Nubank", Pessoa.Ari, fechamento, vencimento));

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T21_PostCartao_SemDono_Devolve400()
    {
        var semPessoa = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest("Nubank", null, null, null));
        var pessoaInexistente = await _client.PostAsJsonAsync(Url, new { nome = "Nubank", pessoa = 3 });

        Assert.Equal(["pessoa"], (await AssertValidacao(semPessoa)).Errors.Keys);
        Assert.Equal(["pessoa"], (await AssertValidacao(pessoaInexistente)).Errors.Keys);
        Assert.Empty(await Listar());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task T21_PostCartao_SemNome_Devolve400(string? nome)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest(nome, Pessoa.Ari, null, null));

        Assert.Equal(["nome"], (await AssertValidacao(response)).Errors.Keys);
    }

    [Theory]
    [InlineData("Nubank")]
    [InlineData("  NUBANK ")]
    [InlineData("Núbank")]
    public async Task T21_PostCartao_NomeRepetidoParaAMesmaPessoa_Devolve422(string nome)
    {
        var existente = await Criar("Nubank", Pessoa.Ari, null, null);

        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest(nome, Pessoa.Ari, 10, 17));

        await AssertRegra(response, CartaoService.NomeRepetidoMessage);
        Assert.Equal([existente], await Listar());
    }

    [Fact]
    public async Task T21_PostCartao_MesmoNomeParaOutraPessoa_Devolve201()
    {
        await Criar("Nubank", Pessoa.Ari, null, null);

        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest("Nubank", Pessoa.Asafe, null, null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, (await Listar()).Count);
    }

    [Fact]
    public async Task T21_PutCartao_EditaNomePessoaEDias_Devolve200()
    {
        var criado = await Criar("Nubank", Pessoa.Ari, null, null);

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{criado.Id}", new EditarCartaoRequest(" Nubank Roxinho ", Pessoa.Asafe, 25, 5));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var esperado = new CartaoResponse(criado.Id, "Nubank Roxinho", Pessoa.Asafe, 25, 5, true);
        Assert.Equal(esperado, await response.Content.ReadFromJsonAsync<CartaoResponse>());
        Assert.Equal([esperado], await Listar());
    }

    [Fact]
    public async Task T21_PutCartao_TirandoOsDias_VoltaParaACompatibilidade()
    {
        var criado = await Criar("Nubank", Pessoa.Ari, 10, 17);

        var response = await _client.PutAsJsonAsync($"{Url}/{criado.Id}", new EditarCartaoRequest("Nubank", Pessoa.Ari, null, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([criado with { DiaFechamento = null, DiaVencimento = null }], await Listar());
    }

    [Theory]
    [InlineData(0, 17, "diaFechamento")]
    [InlineData(32, 17, "diaFechamento")]
    [InlineData(10, 0, "diaVencimento")]
    [InlineData(10, 32, "diaVencimento")]
    [InlineData(10, null, "diaVencimento")]
    public async Task T21_PutCartao_ComDiaInvalido_Devolve400ENaoAltera(int? fechamento, int? vencimento, string campo)
    {
        var criado = await Criar("Nubank", Pessoa.Ari, 3, 10);

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{criado.Id}", new EditarCartaoRequest("Outro", Pessoa.Ari, fechamento, vencimento));

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal([criado], await Listar());
    }

    [Fact]
    public async Task T21_PutCartao_SemDono_Devolve400()
    {
        var criado = await Criar("Nubank", Pessoa.Ari, null, null);

        var response = await _client.PutAsJsonAsync($"{Url}/{criado.Id}", new EditarCartaoRequest("Nubank", null, null, null));

        Assert.Equal(["pessoa"], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal([criado], await Listar());
    }

    [Fact]
    public async Task T21_PutCartao_NomeRepetidoParaAMesmaPessoa_Devolve422_MasOProprioNomeEhAceito()
    {
        var nubank = await Criar("Nubank", Pessoa.Ari, null, null);
        var inter = await Criar("Inter", Pessoa.Ari, null, null);

        var repetido = await _client.PutAsJsonAsync($"{Url}/{inter.Id}", new EditarCartaoRequest("nubank", Pessoa.Ari, null, null));
        var proprio = await _client.PutAsJsonAsync($"{Url}/{nubank.Id}", new EditarCartaoRequest("NUBANK", Pessoa.Ari, 10, 17));

        await AssertRegra(repetido, CartaoService.NomeRepetidoMessage);
        Assert.Equal(HttpStatusCode.OK, proprio.StatusCode);
        Assert.Contains(inter, await Listar());
    }

    [Fact]
    public async Task T21_PutCartao_Inexistente_Devolve404()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/999999", new EditarCartaoRequest("Nubank", Pessoa.Ari, null, null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(CartaoService.NaoEncontradoMessage, problem!.Detail);
    }

    /// <summary>D-28, D-09 e B-13: os dias novos valem só para as compras lançadas depois; a fatura gravada não muda.</summary>
    [Fact]
    public async Task T21_PutCartao_AlterarDiasComCompras_Devolve200ENaoRecalculaAsFaturasGravadas()
    {
        var cartao = await Criar("Nubank", Pessoa.Ari, 10, 17);
        var compraId = await GravarCompra(cartao.Id, new DateOnly(2027, 3, 11),
            faturaReferencia: new DateOnly(2027, 4, 1), faturaVencimento: new DateOnly(2027, 4, 17));

        var response = await _client.PutAsJsonAsync($"{Url}/{cartao.Id}", new EditarCartaoRequest("Nubank", Pessoa.Ari, 25, 5));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([cartao with { DiaFechamento = 25, DiaVencimento = 5 }], await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        var compra = await context.Saidas.AsNoTracking().SingleAsync(s => s.Id == compraId);
        Assert.Equal(new DateOnly(2027, 4, 1), compra.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 4, 17), compra.FaturaVencimento);
    }

    [Fact]
    public async Task T21_PutCartao_TrocarPessoaComCompra_Devolve422_MasMesmaPessoaEhAceita()
    {
        var cartao = await Criar("Nubank", Pessoa.Ari, 10, 17);
        await GravarCompra(cartao.Id, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 17));

        var trocar = await _client.PutAsJsonAsync($"{Url}/{cartao.Id}", new EditarCartaoRequest("Nubank", Pessoa.Asafe, 10, 17));
        var manter = await _client.PutAsJsonAsync($"{Url}/{cartao.Id}", new EditarCartaoRequest("Nubank Ari", Pessoa.Ari, 3, 10));

        await AssertRegra(trocar, CartaoService.PessoaComLancamentosMessage);
        Assert.Equal(HttpStatusCode.OK, manter.StatusCode);
        Assert.Equal([new CartaoResponse(cartao.Id, "Nubank Ari", Pessoa.Ari, 3, 10, true)], await Listar());
    }

    [Fact]
    public async Task T21_PutCartao_TrocarPessoaComSerie_Devolve422()
    {
        var cartao = await Criar("Nubank", Pessoa.Ari, 10, 17);
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.SeriesSaida.Add(SerieSaida.Criar(TipoSerie.Recorrente, "Streaming fictício", CategoriaCasa, 29.90m,
                FormaPagamento.Credito, Pessoa.Ari, cartao.Id, 5, new DateOnly(2027, 1, 1)));
            await context.SaveChangesAsync();
        }

        var trocar = await _client.PutAsJsonAsync($"{Url}/{cartao.Id}", new EditarCartaoRequest("Nubank", Pessoa.Asafe, 10, 17));

        await AssertRegra(trocar, CartaoService.PessoaComLancamentosMessage);
        Assert.Equal([cartao], await Listar());
    }

    [Fact]
    public async Task T21_PutCartao_TrocarPessoaSemLancamentos_Devolve200()
    {
        var cartao = await Criar("Nubank", Pessoa.Ari, null, null);

        var response = await _client.PutAsJsonAsync($"{Url}/{cartao.Id}", new EditarCartaoRequest("Nubank", Pessoa.Asafe, null, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([cartao with { Pessoa = Pessoa.Asafe }], await Listar());
    }

    [Fact]
    public async Task T21_IndiceUnicoDoBanco_SemChecagemPrevia_Devolve422EnaoErro500()
    {
        var nubank = await Criar("Nubank", Pessoa.Ari, null, null);
        var inter = await Criar("Inter", Pessoa.Ari, null, null);
        await using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.SemChecagemPreviaDeNomeDeCartao()));
        using var client = factory.CreateClient();

        var criar = await client.PostAsJsonAsync(Url, new CriarCartaoRequest("nubank", Pessoa.Ari, null, null));
        var editar = await client.PutAsJsonAsync($"{Url}/{inter.Id}", new EditarCartaoRequest("Núbank", Pessoa.Ari, null, null));

        await AssertRegra(criar, CartaoService.NomeRepetidoMessage);
        await AssertRegra(editar, CartaoService.NomeRepetidoMessage);
        Assert.Equal([inter, nubank], await Listar());
    }

    private async Task<List<CartaoResponse>> Listar() =>
        (await _client.GetFromJsonAsync<List<CartaoResponse>>(Url))!;

    private async Task<CartaoResponse> Criar(string nome, Pessoa pessoa, int? diaFechamento, int? diaVencimento)
    {
        var response = await _client.PostAsJsonAsync(Url, new CriarCartaoRequest(nome, pessoa, diaFechamento, diaVencimento));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CartaoResponse>())!;
    }

    private async Task<int> GravarCompra(int cartaoId, DateOnly data, DateOnly faturaReferencia, DateOnly faturaVencimento)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var compra = Saida.Criar(data, CategoriaCasa, "Compra fictícia", 100m, FormaPagamento.Credito, Pessoa.Ari,
            cartaoId: cartaoId, faturaReferencia: faturaReferencia, faturaVencimento: faturaVencimento);
        context.Saidas.Add(compra);
        await context.SaveChangesAsync();
        return compra.Id;
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }

    private static async Task AssertRegra(HttpResponseMessage response, string detail)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(detail, problem.Detail);
    }
}

/// <summary>Repositório de cartões sem a checagem prévia de nome, para quem barra ser o índice único do banco (D-28).</summary>
internal static class CartaoRepositoryFakesExtensions
{
    public static IServiceCollection SemChecagemPreviaDeNomeDeCartao(this IServiceCollection services)
    {
        var original = services.Single(d => d.ServiceType == typeof(ICartaoRepository));
        services.Remove(original);
        services.AddScoped<ICartaoRepository>(provider =>
            new SemChecagemPrevia((ICartaoRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!)));
        return services;
    }

    private sealed class SemChecagemPrevia(ICartaoRepository inner) : ICartaoRepository
    {
        public Task<IReadOnlyList<Cartao>> ListAsync(CancellationToken cancellationToken = default) =>
            inner.ListAsync(cancellationToken);

        public Task AddAsync(Cartao entity, CancellationToken cancellationToken = default) =>
            inner.AddAsync(entity, cancellationToken);

        public Task<Cartao?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            inner.GetByIdAsync(id, cancellationToken);

        public Task<bool> NameExistsAsync(Pessoa pessoa, string nome, int? exceptId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task UpdateAsync(Cartao entity, CancellationToken cancellationToken = default) =>
            inner.UpdateAsync(entity, cancellationToken);

        public Task<bool> HasLancamentosAsync(int cartaoId, CancellationToken cancellationToken = default) =>
            inner.HasLancamentosAsync(cartaoId, cancellationToken);
    }
}
