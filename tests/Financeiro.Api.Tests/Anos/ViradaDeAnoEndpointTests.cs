using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Anos;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Depositos;
using Financeiro.Application.Entradas;
using Financeiro.Application.Paineis;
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
/// T-35: <c>POST /anos/{ano}/virar</c> contra o banco <c>financeiro_test</c> (RF-20, RN-18, CA-24, D-47).
/// A idempotência formal (CA-25) é da T-36. Dados fictícios (C-23).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class ViradaDeAnoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const int CategoriaCasa = 1;
    private const int CategoriaVeiculos = 2;

    /// <summary>D-47: a virada só aceita até o ano atual + 1; em 2027, o ano novo é 2028.</summary>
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

    /// <summary>CA-24: Internet o ano todo, Mecânica até março, e os saldos finais de 2027 iniciam 2028.</summary>
    [Fact]
    public async Task CA24_VirarPara2028_InternetOAnoTodo_MecanicaAteMarco_ESaldosFinaisViramIniciais()
    {
        await Configurar(2027, 5000m, 2000m);
        var cofrinho = (await Lancar<CofrinhoResponse>("/api/cofrinhos",
            new CriarCofrinhoRequest("Teste Ari", TitularCofrinho.Ari, null, 100m, 0m))).Id;
        await Lancar<DepositoResponse>($"/api/cofrinhos/{cofrinho}/depositos",
            new DepositoRequest(new DateOnly(2027, 6, 1), 50m, Pessoa.Ari));
        var internet = await Recorrente("Internet", new DateOnly(2027, 1, 10), valor: 99.90m);
        await Lancar<SerieSaidaResponse>("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 11, 5), CategoriaVeiculos, "Mecânica", 200m, FormaPagamento.Pix, Pessoa.Asafe,
            Vencimento: new DateOnly(2027, 11, 5), Parcelas: 5));

        var resumo = await Virar(2028);

        Assert.Equal((2028, 12), (resumo.Ano, resumo.TotalDeSaidas));
        Assert.Equal(
            new SerieEstendidaResponse(internet, "Internet", 12, new DateOnly(2028, 1, 10), new DateOnly(2028, 12, 10)),
            Assert.Single(resumo.Series));

        var saidas2028 = await Saidas(2028);
        var internet2028 = saidas2028.Where(s => s.Descricao == "Internet").ToList();
        Assert.Equal(Enumerable.Range(1, 12).Select(mes => new DateOnly(2028, mes, 10)), internet2028.Select(s => s.Data));
        Assert.All(internet2028, s => Assert.Equal(
            (internet, 99.90m, CategoriaCasa, FormaPagamento.Pix, Pessoa.Ari, s.Data, SituacaoConta.Pendente),
            (s.SerieId, s.Valor, s.CategoriaId, s.Forma, s.Pessoa, s.Vencimento, s.Situacao)));
        Assert.Equal([1, 2, 3], saidas2028.Where(s => s.Descricao == "Mecânica").Select(s => s.Data.Month));

        // RN-18(a): Ari 5.000 − 50 − 12 × 99,90; Asafe 2.000 − 2 × 200; cofrinho 100 + 50.
        foreach (var (pessoa, disponivel, reservado) in new[] { (Pessoa.Ari, 3751.20m, 150m), (Pessoa.Asafe, 1600m, 0m) })
        {
            var fimDe2027 = await Painel($"?ano=2027&posicao=12&pessoa={(int)pessoa}");
            var inicioDe2028 = await Painel($"?ano=2028&posicao=inicio&pessoa={(int)pessoa}");
            Assert.Equal((disponivel, reservado), (fimDe2027.Disponivel, fimDe2027.Reservado));
            Assert.Equal((disponivel, reservado), (inicioDe2028.Disponivel, inicioDe2028.Reservado));
        }

        // O ano novo parte desse saldo: em janeiro, só a Internet sai da conta da Ari.
        Assert.Equal(3751.20m - 99.90m, (await Painel($"?ano=2028&mes=1&pessoa={(int)Pessoa.Ari}")).Disponivel);
        Assert.Equal(150m, (await _client.GetFromJsonAsync<SaldoCofrinhoResponse>(
            $"/api/cofrinhos/{cofrinho}/saldo?data=2028-01-01"))!.Saldo);

        // E nada é gravado: a configuração continua a do primeiro ano (RN-21).
        Assert.Equal(
            new ConfiguracaoResponse(2027, 5000m, 2000m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
    }

    [Fact]
    public async Task RN18_DataFinal_LimitaAGeracao_EFimAntesDoAnoNovoEhIgnorado()
    {
        var inicio = new DateOnly(2027, 1, 31);
        await Recorrente("Terminou", inicio, fim: new DateOnly(2027, 12, 31));
        var noAnoNovo = await Recorrente("No ano novo", inicio, fim: new DateOnly(2028, 2, 1));
        var depois = await Recorrente("Depois", inicio, fim: new DateOnly(2029, 5, 1));

        var resumo = await Virar(2028);

        Assert.Equal([(noAnoNovo, 2), (depois, 12)], resumo.Series.Select(s => (s.SerieId, s.SaidasCriadas)));
        // B-11: dia 31 em fevereiro de ano bissexto.
        Assert.Equal(
            [new DateOnly(2028, 1, 31), new DateOnly(2028, 2, 29)],
            (await Saidas(2028)).Where(s => s.SerieId == noAnoNovo).Select(s => s.Data));
    }

    [Fact]
    public async Task RN18_SerieDesativada_EhIgnorada()
    {
        await Recorrente("Academia", new DateOnly(2027, 1, 10));
        var outubro = (await Saidas(2027)).Single(s => s.Data.Month == 10);
        var response = await _client.DeleteAsync($"/api/saidas/{outubro.Id}?escopo=esta-e-proximas");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        AssertVazio(await Virar(2028), 2028);
        Assert.Empty(await Saidas(2028));
    }

    /// <summary>D-35 e D-47: dezembro excluído com "só esta" não volta, e o ano novo sai completo.</summary>
    [Fact]
    public async Task RN18_MesExcluidoComSoEsta_NaoVolta()
    {
        await Recorrente("Internet", new DateOnly(2027, 1, 10));
        var dezembro = (await Saidas(2027)).Single(s => s.Data.Month == 12);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/saidas/{dezembro.Id}")).StatusCode);

        Assert.Equal(12, (await Virar(2028)).TotalDeSaidas);

        Assert.Equal(11, (await Saidas(2027)).Count);
        Assert.Equal(12, (await Saidas(2028)).Count);
    }

    /// <summary>D-35: "esta e as próximas" muda a série, e a virada usa os dados novos.</summary>
    [Fact]
    public async Task RN18_SerieEditada_GeraComOsDadosNovos()
    {
        await Recorrente("Internet", new DateOnly(2027, 1, 10));
        var julho = (await Saidas(2027)).Single(s => s.Data.Month == 7);
        var edicao = await _client.PutAsJsonAsync($"/api/saidas/{julho.Id}?escopo=esta-e-proximas", new SaidaRequest(
            julho.Data, CategoriaCasa, "Internet fibra", 120m, FormaPagamento.Pix, Pessoa.Asafe, Vencimento: julho.Vencimento));
        Assert.Equal(HttpStatusCode.OK, edicao.StatusCode);

        await Virar(2028);

        Assert.All(await Saidas(2028), s => Assert.Equal(
            ("Internet fibra", 120m, Pessoa.Asafe), (s.Descricao, s.Valor, s.Pessoa)));
    }

    /// <summary>D-34 e PA-09: o cofrinho e a pessoa vêm da série, sem bloqueio de saldo (o cofrinho está zerado).</summary>
    [Fact]
    public async Task RN18_SeriePagaComCofrinhoCompartilhado_GeraComOCofrinhoEAPessoa()
    {
        var cofrinho = (await Lancar<CofrinhoResponse>("/api/cofrinhos",
            new CriarCofrinhoRequest("Teste casal", TitularCofrinho.Compartilhado, null, 0m, 0m))).Id;
        await Lancar<SerieSaidaResponse>("/api/saidas", new SaidaRequest(
            new DateOnly(2027, 10, 15), CategoriaVeiculos, "Seguro", 80m, FormaPagamento.Cofrinho,
            CofrinhoId: cofrinho, PessoaCofrinho: Pessoa.Asafe,
            Vencimento: new DateOnly(2027, 10, 15), Recorrencia: new RecorrenciaRequest("mensal")));

        Assert.Equal(12, (await Virar(2028)).TotalDeSaidas);

        Assert.All(await Saidas(2028), s => Assert.Equal(
            (FormaPagamento.Cofrinho, cofrinho, Pessoa.Asafe, Pessoa.Asafe),
            (s.Forma, s.CofrinhoId, s.PessoaCofrinho, s.Responsavel)));
    }

    /// <summary>RN-08, D-09 e D-10: cada saída recebe a fatura da sua data; no cartão sem dias, vence na data dela.</summary>
    [Fact]
    public async Task RN18_SerieNoCredito_RecebeAFaturaDeCadaSaida()
    {
        var comDias = await CriarCartao("Com dias", 10, 17);
        var semDias = await CriarCartao("Sem dias", null, null);
        await Recorrente("Streaming", new DateOnly(2027, 12, 20), FormaPagamento.Credito, comDias);
        await Recorrente("Revista", new DateOnly(2027, 12, 20), FormaPagamento.Credito, semDias);

        Assert.Equal(24, (await Virar(2028)).TotalDeSaidas);

        var saidas = await Saidas(2028);
        // Depois do fechamento (10): a fatura é a do mês seguinte, e a de dezembro cai em 2029.
        Assert.Equal(
            Enumerable.Range(1, 12).Select(mes => new DateOnly(2028, mes, 1).AddMonths(1))
                .Select(referencia => ((DateOnly?)referencia, (DateOnly?)referencia.AddDays(16))),
            saidas.Where(s => s.CartaoId == comDias).Select(s => (s.FaturaReferencia, s.FaturaVencimento)));
        Assert.All(saidas.Where(s => s.CartaoId == semDias), s => Assert.Equal(s.Data, s.FaturaVencimento));
        Assert.All(saidas, s => Assert.Equal(Pessoa.Ari, s.Pessoa));
    }

    /// <summary>RN-18(c) e (d): as parcelas ficam como estão; saída única, entrada e depósito não são copiados.</summary>
    [Fact]
    public async Task RN18_ParcelasPermanecem_EUnicasEntradasEDepositosNaoSaoCopiados()
    {
        await Configurar(2027, 5000m, 5000m);
        var dia = new DateOnly(2027, 12, 5);
        await Lancar<SerieSaidaResponse>("/api/saidas", new SaidaRequest(
            dia, CategoriaCasa, "Geladeira", 300m, FormaPagamento.Pix, Pessoa.Ari, Vencimento: dia, Parcelas: 4));
        await Lancar<SaidaResponse>("/api/saidas", new SaidaRequest(
            dia, CategoriaCasa, "Presente", 50m, FormaPagamento.Pix, Pessoa.Ari));
        await Lancar<EntradaResponse>("/api/entradas", new EntradaRequest(dia, TipoEntrada.SalarioFixo, 1000m, Pessoa.Ari, null));
        await Lancar<DepositoResponse>("/api/cofrinhos/1/depositos", new DepositoRequest(dia, 10m, Pessoa.Ari));
        var parcelas = await Saidas(2028);
        Assert.Equal([2, 3, 4], parcelas.Select(s => s.NumeroParcela));

        AssertVazio(await Virar(2028), 2028);

        Assert.Equal(parcelas, await Saidas(2028));
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal((5, 1, 1), (
            await context.Saidas.CountAsync(), await context.Entradas.CountAsync(), await context.DepositosCofrinho.CountAsync()));
    }

    /// <summary>D-47: virar 2029 sem ter virado 2028 preenche os dois anos.</summary>
    [Fact]
    public async Task RN18_AnoPulado_GeraTambemOsMesesQueFaltam()
    {
        await Recorrente("Internet", new DateOnly(2027, 1, 10));
        _clock.Today = new DateOnly(2028, 12, 31);

        var serie = Assert.Single((await Virar(2029)).Series);

        Assert.Equal(
            (24, new DateOnly(2028, 1, 10), new DateOnly(2029, 12, 10)),
            (serie.SaidasCriadas, serie.PrimeiraData, serie.UltimaData));
    }

    /// <summary>B-05 e D-47: cadastro desativado não derruba a virada nem some com a conta.</summary>
    [Fact]
    public async Task RN18_CartaoDesativado_SerieAtivaContinua()
    {
        var cartao = await CriarCartao("Teste", 10, 17);
        await Recorrente("Streaming", new DateOnly(2027, 1, 5), FormaPagamento.Credito, cartao);
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            await context.Cartoes.Where(c => c.Id == cartao).ExecuteUpdateAsync(c => c.SetProperty(x => x.Ativo, false));
        }

        Assert.Equal(12, (await Virar(2028)).TotalDeSaidas);
    }

    /// <summary>D-33: a falha depois de gravar uma série inteira e o começo da outra não deixa nada.</summary>
    [Fact]
    public async Task RN18_FalhaNoMeio_NaoDeixaNada()
    {
        await Recorrente("Internet", new DateOnly(2027, 1, 10));
        await Recorrente("Aluguel", new DateOnly(2027, 1, 5));
        var gravadas = new List<int>();
        await using var baseFactory = new TestApiFactory(database, _clock).EnsureTestDatabase();
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var original = services.Single(d => d.ServiceType == typeof(ISaidaRepository));
            services.Remove(original);
            services.AddScoped(provider => FalhaNoMeio.Criar(
                (ISaidaRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!), gravadas));
        }));
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/anos/2028/virar", null);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        // Antes da falha, 15 saídas das duas séries receberam id do banco, dentro da transação.
        Assert.Equal(15, gravadas.Count);
        Assert.DoesNotContain(0, gravadas);
        Assert.Empty(await Saidas(2028));
        Assert.Equal(24, (await Saidas(2027)).Count);

        // Sem a falha, a mesma virada funciona por inteiro.
        Assert.Equal(24, (await Virar(2028)).TotalDeSaidas);
    }

    [Fact]
    public async Task RN18_SemSerieESemConfiguracao_DevolveResumoVazio() => AssertVazio(await Virar(2028), 2028);

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("9999")]
    [InlineData("-5")]
    [InlineData("abc")]
    public async Task RN18_AnoInvalido_Retorna400(string ano)
    {
        var response = await _client.PostAsync($"/api/anos/{ano}/virar", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await response.Content.ReadFromJsonAsync<ProblemDetails>());
    }

    /// <summary>RN-21 e D-47: o ano inicial tem saldo digitado; a virada só cria os anos depois dele.</summary>
    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public async Task RN18_AnoAteOInicialDaConfiguracao_Retorna422_ENadaMuda(int ano)
    {
        await Configurar(2027, 0m, 0m);
        await Recorrente("Internet", new DateOnly(2025, 1, 10));

        var response = await _client.PostAsync($"/api/anos/{ano}/virar", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("2027", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        Assert.Empty(await Saidas(ano));
    }

    /// <summary>D-47: o ano atual + 1 é aceito em qualquer dia do ano, e o limite acompanha o relógio.</summary>
    [Fact]
    public async Task RN18_AnoAtualMaisUm_EhAceito()
    {
        await Recorrente("Internet", new DateOnly(2027, 1, 10));
        _clock.Today = new DateOnly(2027, 1, 1);
        Assert.Equal(12, (await Virar(2028)).TotalDeSaidas);

        _clock.Today = new DateOnly(2028, 1, 1);
        Assert.Equal(12, (await Virar(2029)).TotalDeSaidas);
    }

    /// <summary>D-47: acima do ano atual + 1 é recusado, com ou sem configuração, e nada é gravado.</summary>
    [Theory]
    [InlineData(2029, false)]
    [InlineData(2029, true)]
    [InlineData(2208, false)]
    public async Task RN18_AnoAcimaDoAtualMaisUm_Retorna422_ENadaMuda(int ano, bool comConfiguracao)
    {
        if (comConfiguracao)
        {
            await Configurar(2027, 0m, 0m);
        }

        await Recorrente("Internet", new DateOnly(2027, 1, 10));

        var response = await _client.PostAsync($"/api/anos/{ano}/virar", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(
            "Só é possível virar até o ano seguinte ao atual (2028).",
            (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(12, await context.Saidas.CountAsync());
    }

    private static void AssertVazio(ViradaDeAnoResponse resumo, int ano)
    {
        Assert.Equal((ano, 0), (resumo.Ano, resumo.TotalDeSaidas));
        Assert.Empty(resumo.Series);
    }

    private async Task<ViradaDeAnoResponse> Virar(int ano)
    {
        var response = await _client.PostAsync($"/api/anos/{ano}/virar", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ViradaDeAnoResponse>())!;
    }

    /// <summary>Cria uma recorrente a partir de <paramref name="inicio"/>, com vencimento no mesmo dia; devolve o id da série.</summary>
    private async Task<int> Recorrente(
        string descricao,
        DateOnly inicio,
        FormaPagamento forma = FormaPagamento.Pix,
        int? cartaoId = null,
        DateOnly? fim = null,
        decimal valor = 50m) =>
        (await Lancar<SerieSaidaResponse>("/api/saidas", new SaidaRequest(
            inicio, CategoriaCasa, descricao, valor, forma,
            forma == FormaPagamento.Pix ? Pessoa.Ari : null, cartaoId,
            Vencimento: inicio, Recorrencia: new RecorrenciaRequest("mensal", fim)))).Id;

    private async Task<int> CriarCartao(string nome, int? diaFechamento, int? diaVencimento) =>
        (await Lancar<CartaoResponse>("/api/cartoes", new CriarCartaoRequest(nome, Pessoa.Ari, diaFechamento, diaVencimento))).Id;

    private async Task Configurar(int ano, decimal saldoAri, decimal saldoAsafe)
    {
        var response = await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(ano, saldoAri, saldoAsafe));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<TResposta> Lancar<TResposta>(string rota, object corpo)
    {
        var response = await _client.PostAsJsonAsync(rota, corpo);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TResposta>())!;
    }

    private async Task<List<SaidaResponse>> Saidas(int ano) =>
        (await _client.GetFromJsonAsync<List<SaidaResponse>>($"/api/saidas?ano={ano}"))!;

    private async Task<PainelResponse> Painel(string query) =>
        (await _client.GetFromJsonAsync<PainelResponse>($"/api/painel{query}"))!;

    /// <summary>Repositório que grava de verdade as 15 primeiras saídas e então falha; o resto vai direto ao original.</summary>
    public class FalhaNoMeio : DispatchProxy
    {
        private ISaidaRepository _original = null!;
        private List<int> _gravadas = null!;

        public static ISaidaRepository Criar(ISaidaRepository original, List<int> gravadas)
        {
            var proxy = Create<ISaidaRepository, FalhaNoMeio>();
            ((FalhaNoMeio)(object)proxy)._original = original;
            ((FalhaNoMeio)(object)proxy)._gravadas = gravadas;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name == nameof(ISaidaRepository.AddRangeAsync)
                ? GravarEFalhar(((IEnumerable<Saida>)args![0]!).Take(15).ToList())
                : targetMethod.Invoke(_original, args);

        private async Task GravarEFalhar(List<Saida> saidas)
        {
            await _original.AddRangeAsync(saidas);
            _gravadas.AddRange(saidas.Select(s => s.Id));
            throw new InvalidOperationException("Falha simulada no meio da virada.");
        }
    }
}
