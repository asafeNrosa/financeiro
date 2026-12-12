using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Anos;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Tests.Fakes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Anos;

/// <summary>
/// T-36: virar o mesmo ano de novo, em seguida ou ao mesmo tempo, nunca duplica (B-14, CA-25, D-48), contra o banco
/// <c>financeiro_test</c>. Dados fictícios (C-23).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class IdempotenciaDaViradaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;
    private const int SeriesDoCenario = 4;

    private static readonly DateOnly Inicio = new(2027, 1, 10);

    private readonly FakeClock _clock = new(new DateOnly(2027, 12, 31));
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database, _clock).EnsureTestDatabase();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    /// <summary>CA-25: 2028 já criado; virar de novo, duas vezes, informa zero criadas e não muda nenhuma saída.</summary>
    [Fact]
    public async Task CA25_VirarDeNovo_NaoDuplicaNada_EInformaZeroCriadas()
    {
        await LancarCenario();
        Assert.Equal(SeriesDoCenario * 12, (await Virar(2028)).TotalDeSaidas);
        var depoisDaPrimeira = await Saidas();
        await AssertDozePorSerie(2028);

        for (var vez = 2; vez <= 3; vez++)
        {
            var resumo = await Virar(2028);

            Assert.Equal((2028, 0), (resumo.Ano, resumo.TotalDeSaidas));
            Assert.Empty(resumo.Series);
            Assert.Equal(depoisDaPrimeira, await Saidas());
        }
    }

    /// <summary>CA-25 e D-35: o dezembro excluído com "só esta" não volta, nem o de 2027 nem o de 2028.</summary>
    [Fact]
    public async Task CA25_DezembroExcluidoComSoEsta_ContinuaNaoVoltando()
    {
        await Recorrente("Internet", FormaPagamento.Pix, Pessoa.Ari);
        await ExcluirSoEsta(new DateOnly(2027, 12, 10));
        Assert.Equal(12, (await Virar(2028)).TotalDeSaidas);
        await ExcluirSoEsta(new DateOnly(2028, 12, 10));

        Assert.Equal(0, (await Virar(2028)).TotalDeSaidas);
        Assert.Equal(0, (await Virar(2028)).TotalDeSaidas);

        var saidas = await Saidas();
        Assert.Equal(11, saidas.Count(s => s.Data.Year == 2027));
        Assert.Equal(11, saidas.Count(s => s.Data.Year == 2028));
        Assert.DoesNotContain(saidas, s => s.Data.Month == 12);
    }

    /// <summary>
    /// B-14 e D-48: as duas viradas leem as séries antes de qualquer uma gravar, então as duas passam pela checagem do
    /// serviço. O índice único deixa uma só gravar; a outra recebe 422 e não deixa nada pela metade.
    /// </summary>
    [Fact]
    public async Task CA25_DuasViradasQuePassamPelaChecagem_UmaGrava_AOutraRecebe422()
    {
        await LancarCenario();
        var encontro = new Encontro(participantes: 2);
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var original = services.Single(d => d.ServiceType == typeof(IRecorrenteAtivaRepository));
            services.Remove(original);
            services.AddScoped<IRecorrenteAtivaRepository>(provider => new LeituraSimultanea(
                (IRecorrenteAtivaRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
                encontro));
        }));
        using var client = factory.CreateClient();

        var respostas = await Task.WhenAll(
            client.PostAsync("/api/anos/2028/virar", null), client.PostAsync("/api/anos/2028/virar", null));

        var aceita = Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(
            SeriesDoCenario * 12, (await aceita.Content.ReadFromJsonAsync<ViradaDeAnoResponse>())!.TotalDeSaidas);
        var recusada = Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        Assert.Equal(
            ViradaDeAnoService.ViradaSimultaneaMessage,
            (await recusada.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        await AssertDozePorSerie(2028);

        // Tentar de novo, como pede a mensagem, não cria nada.
        Assert.Equal(0, (await Virar(2028)).TotalDeSaidas);
    }

    /// <summary>B-14: sem combinar o momento, cada virada simultânea devolve 200 ou 422, e só uma cria as saídas.</summary>
    [Fact]
    public async Task CA25_ViradasSimultaneas_DeixamUmSoConjuntoDeSaidas()
    {
        await LancarCenario();

        for (var ano = 2028; ano <= 2032; ano++)
        {
            _clock.Today = new DateOnly(ano - 1, 12, 31);

            var respostas = await Task.WhenAll(
                Enumerable.Range(0, 2).Select(_ => _client.PostAsync($"/api/anos/{ano}/virar", null)));

            var criadas = new List<int>();
            foreach (var resposta in respostas)
            {
                Assert.Contains(resposta.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity });
                if (resposta.StatusCode == HttpStatusCode.OK)
                {
                    criadas.Add((await resposta.Content.ReadFromJsonAsync<ViradaDeAnoResponse>())!.TotalDeSaidas);
                }
            }

            Assert.Equal(SeriesDoCenario * 12, criadas.Sum());
            await AssertDozePorSerie(ano);
        }
    }

    /// <summary>
    /// D-48: impasse no banco. Outra transação segura a segunda série e depois pede a primeira, que a virada já gravou;
    /// por ser a maior, é a da virada que o banco desfaz. A resposta é o mesmo 422, e nada dela fica gravado.
    /// </summary>
    [Fact]
    public async Task B14_ImpasseNoBanco_Retorna422_ENadaFicaPelaMetade()
    {
        var primeira = await Recorrente("Internet", FormaPagamento.Pix, Pessoa.Ari);
        var segunda = await Recorrente("Aluguel", FormaPagamento.Pix, Pessoa.Ari);
        var janeiro = new DateOnly(2028, 1, 10);
        await using var context = database.CreateContext(TimeProvider.System);
        await using var transacao = await context.Database.BeginTransactionAsync();
        context.Saidas.AddRange(Enumerable.Range(0, 300).Select(_ => NovaSaida(serieId: null)));
        context.Saidas.Add(NovaSaida(segunda, janeiro));
        await context.SaveChangesAsync();

        var virada = _client.PostAsync("/api/anos/2028/virar", null);
        await Task.Delay(TimeSpan.FromSeconds(2)); // a virada grava a primeira série e fica esperando a segunda
        context.Saidas.Add(NovaSaida(primeira, janeiro));
        await context.SaveChangesAsync();
        await transacao.CommitAsync();
        var resposta = await virada;

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(
            ViradaDeAnoService.ViradaSimultaneaMessage, (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        Assert.Equal([janeiro, janeiro], (await Saidas()).Where(s => s.Data.Year == 2028).Select(s => s.Data));
    }

    /// <summary>D-48: o índice recusa a mesma série na mesma data, mas não as avulsas nem séries diferentes.</summary>
    [Fact]
    public async Task B14_IndiceUnico_SoRecusaAMesmaSerieNaMesmaData()
    {
        var serie = await Recorrente("Internet", FormaPagamento.Pix, Pessoa.Ari);
        await Recorrente("Aluguel", FormaPagamento.Pix, Pessoa.Ari); // mesma data, outra série
        using var scope = _factory.Services.CreateScope();
        var repositorio = scope.ServiceProvider.GetRequiredService<ISaidaRepository>();

        await repositorio.AddRangeAsync([NovaSaida(serieId: null), NovaSaida(serieId: null)]);
        await Assert.ThrowsAsync<UniqueConstraintException>(() => repositorio.AddAsync(NovaSaida(serie)));

        Assert.Equal(26, (await Saidas()).Count);
    }

    private static Saida NovaSaida(int? serieId, DateOnly? data = null) =>
        Saida.Criar(data ?? Inicio, CategoriaCasa, "Teste", 10m, FormaPagamento.Pix, Pessoa.Ari, serieId: serieId);

    /// <summary>Recorrentes por PIX, no crédito e com cofrinho, e uma por PIX com o dezembro de 2027 excluído.</summary>
    private async Task LancarCenario()
    {
        var cartao = (await Lancar<CartaoResponse>("/api/cartoes", new CriarCartaoRequest("Teste", Pessoa.Ari, 5, 15))).Id;
        var cofrinho = (await Lancar<CofrinhoResponse>("/api/cofrinhos",
            new CriarCofrinhoRequest("Teste", TitularCofrinho.Asafe, null, 0m, 0m))).Id;

        await Recorrente("Academia", FormaPagamento.Pix, Pessoa.Asafe);
        await ExcluirSoEsta(new DateOnly(2027, 12, 10));
        await Recorrente("Internet", FormaPagamento.Pix, Pessoa.Ari);
        await Recorrente("Streaming", FormaPagamento.Credito, cartaoId: cartao);
        await Recorrente("Seguro", FormaPagamento.Cofrinho, cofrinhoId: cofrinho);
    }

    private async Task AssertDozePorSerie(int ano)
    {
        var porSerie = (await Saidas()).Where(s => s.Data.Year == ano).GroupBy(s => s.SerieId).ToList();
        Assert.Equal(SeriesDoCenario, porSerie.Count);
        Assert.All(porSerie, serie => Assert.Equal(
            Enumerable.Range(1, 12).Select(mes => new DateOnly(ano, mes, 10)), serie.Select(s => s.Data)));
    }

    private async Task ExcluirSoEsta(DateOnly data)
    {
        var saida = Assert.Single(await Saidas(), s => s.Data == data);
        var response = await _client.DeleteAsync($"/api/saidas/{saida.Id}?escopo=somente-esta");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<int> Recorrente(
        string descricao, FormaPagamento forma, Pessoa? pessoa = null, int? cartaoId = null, int? cofrinhoId = null) =>
        (await Lancar<SerieSaidaResponse>("/api/saidas", new SaidaRequest(
            Inicio, CategoriaCasa, descricao, 50m, forma, pessoa, cartaoId, cofrinhoId,
            Vencimento: Inicio, Recorrencia: new RecorrenciaRequest("mensal")))).Id;

    private async Task<ViradaDeAnoResponse> Virar(int ano)
    {
        var response = await _client.PostAsync($"/api/anos/{ano}/virar", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ViradaDeAnoResponse>())!;
    }

    private async Task<TResposta> Lancar<TResposta>(string rota, object corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TResposta>())!;
    }

    private async Task<List<SaidaResponse>> Saidas() =>
        (await _client.GetFromJsonAsync<List<SaidaResponse>>("/api/saidas"))!;

    /// <summary>Segura quem chega até todos os participantes chegarem.</summary>
    private sealed class Encontro(int participantes)
    {
        private readonly TaskCompletionSource _completo = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _faltam = participantes;

        public Task ChegarAsync()
        {
            if (Interlocked.Decrement(ref _faltam) == 0)
            {
                _completo.SetResult();
            }

            return _completo.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    private sealed class LeituraSimultanea(IRecorrenteAtivaRepository inner, Encontro encontro) : IRecorrenteAtivaRepository
    {
        public async Task<IReadOnlyList<RecorrenteAtiva>> ListRecorrentesAtivasAsync(CancellationToken cancellationToken = default)
        {
            var lidas = await inner.ListRecorrentesAtivasAsync(cancellationToken);
            await encontro.ChegarAsync();
            return lidas;
        }
    }
}
