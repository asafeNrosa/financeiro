using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Financeiro.Api.Tests.Saidas;

/// <summary>
/// T-24: séries recorrentes e parceladas pelo <c>POST /saidas</c>, contra o banco <c>financeiro_test</c>
/// (RF-07, RF-08, RN-08, RN-20, PA-05, PA-09, B-02, D-08, D-09, D-10, D-33, D-34). Usa as categorias e os cofrinhos
/// da carga inicial (todos com saldo zero).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class SerieSaidaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/saidas";
    private const int CategoriaCasa = 1;
    private const int CategoriaVeiculos = 2;
    private const int CofrinhoAriDiaADia = 1;
    private const int CofrinhoCompartilhado1 = 6;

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

    // CA-05 (RF-07): parcelada gera uma saída por parcela, com o valor de cada parcela.

    [Fact]
    public async Task CA05_MecanicaCarro612_50Em5Parcelas_APartirDeJaneiro_GeraDeJaneiroAMaio_ENadaEmJunho()
    {
        var request = Parcelada("Mecânica carro", 612.50m, 5, new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 15))
            with { CategoriaId = CategoriaVeiculos };

        var serie = await CriarSerie(request);

        Assert.NotEqual(0, serie.Id);
        Assert.Equal(TipoSerie.Parcelada, serie.Tipo);
        Assert.Equal(5, serie.TotalParcelas);
        Assert.Equal(612.50m, serie.Valor);
        Assert.Equal(15, serie.DiaVencimento);
        Assert.Equal(new DateOnly(2027, 1, 5), serie.DataInicio);
        Assert.Equal(Enumerable.Range(1, 5).Select(m => new DateOnly(2027, m, 15)), serie.Saidas.Select(s => s.Data));
        Assert.Equal(serie.Saidas.Select(s => s.Data), serie.Saidas.Select(s => s.Vencimento!.Value));
        Assert.All(serie.Saidas, s => Assert.Equal(612.50m, s.Valor));
        Assert.Equal([1, 2, 3, 4, 5], serie.Saidas.Select(s => s.NumeroParcela!.Value));
        Assert.All(serie.Saidas, s => Assert.Equal(serie.Id, s.SerieId));
        Assert.All(serie.Saidas, s => Assert.Equal(SituacaoConta.Pendente, s.Situacao));
        Assert.All(serie.Saidas, s => Assert.Equal(Pessoa.Ari, s.Responsavel));

        Assert.Equal(serie.Saidas, await Listar("?ano=2027"));
        Assert.Single(await Listar("?ano=2027&mes=5"));
        Assert.Empty(await Listar("?ano=2027&mes=6"));

        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(1, await context.SeriesSaida.CountAsync());
        Assert.Equal(5, await context.Saidas.CountAsync(s => s.SerieId == serie.Id));
        Assert.Equal(3062.50m, await context.Saidas.SumAsync(s => s.Valor));
    }

    // CA-20 (RF-08, PA-05): conta fixa sem data de vencimento é recusada.

    [Fact]
    public async Task CA20_ContaFixaRecorrenteSemVencimento_Devolve400InformandoOMotivo_ENadaEhGravado()
    {
        var request = Recorrente("Internet", 99.90m, new DateOnly(2027, 1, 10), null);

        var problem = await AssertValidacao(await _client.PostAsJsonAsync(Url, request));

        Assert.Equal(["vencimento"], problem.Errors.Keys);
        Assert.Equal(["Conta fixa (recorrente ou parcelada) exige a data de vencimento."], problem.Errors["vencimento"]);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task CA20_ContaFixaParceladaSemVencimento_Devolve400InformandoOMotivo_ENadaEhGravado()
    {
        var request = Parcelada("Mecânica carro", 612.50m, 5, new DateOnly(2027, 1, 5), null);

        var problem = await AssertValidacao(await _client.PostAsJsonAsync(Url, request));

        Assert.Equal(["vencimento"], problem.Errors.Keys);
        await AssertNadaGravado();
    }

    // CA-27 (B-02): parcelas que passam de dezembro continuam no ano seguinte.

    [Fact]
    public async Task CA27_12ParcelasDe300_APartirDeOutubro2027_GeraDeOutubroADezembroDe2027_EDeJaneiroASetembroDe2028()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 12, new DateOnly(2027, 10, 1), new DateOnly(2027, 10, 20)));

        var esperadas = Enumerable.Range(0, 12).Select(i => new DateOnly(2027, 10, 20).AddMonths(i)).ToList();
        Assert.Equal(esperadas, serie.Saidas.Select(s => s.Data));
        Assert.All(serie.Saidas, s => Assert.Equal(300m, s.Valor));
        Assert.All(serie.Saidas, s => Assert.Equal(serie.Id, s.SerieId));
        Assert.Equal(Enumerable.Range(1, 12), serie.Saidas.Select(s => s.NumeroParcela!.Value));

        Assert.Equal([10, 11, 12], (await Listar("?ano=2027")).Select(s => s.Data.Month));
        Assert.Equal(Enumerable.Range(1, 9), (await Listar("?ano=2028")).Select(s => s.Data.Month));
        Assert.Empty(await Listar("?ano=2028&mes=10"));

        await using var context = database.CreateContext(TimeProvider.System);
        var gravadas = await context.Saidas.OrderBy(s => s.Data).ToListAsync();
        Assert.Equal(12, gravadas.Count);
        Assert.All(gravadas, s => Assert.Equal(serie.Id, s.SerieId));
        Assert.DoesNotContain(gravadas, s => s.SerieId == 0);
        Assert.NotNull(await context.SeriesSaida.SingleOrDefaultAsync(s => s.Id == serie.Id));
    }

    // Recorrente (D-08, D-33): até o mês do fim ou dezembro do ano da data de início.

    [Fact]
    public async Task T24_RecorrenteSemFim_GeraTodoMesAteDezembroDoAnoDaDataDeInicio()
    {
        var serie = await CriarSerie(Recorrente("Internet", 99.90m, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 10)));

        Assert.Equal(TipoSerie.Recorrente, serie.Tipo);
        Assert.Null(serie.DataFim);
        Assert.Null(serie.TotalParcelas);
        Assert.Equal(Enumerable.Range(3, 10).Select(m => new DateOnly(2027, m, 10)), serie.Saidas.Select(s => s.Data));
        Assert.All(serie.Saidas, s => Assert.Equal(99.90m, s.Valor));
        Assert.All(serie.Saidas, s => Assert.Null(s.NumeroParcela));
        Assert.All(serie.Saidas, s => Assert.Equal(serie.Id, s.SerieId));
        Assert.Empty(await Listar("?ano=2028"));
    }

    [Fact]
    public async Task T24_RecorrenteComFimNoMesmoAno_ParaNoMesDoFim()
    {
        var request = Recorrente("Academia", 120m, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 5))
            with { Recorrencia = new RecorrenciaRequest("mensal", new DateOnly(2027, 6, 1)) };

        var serie = await CriarSerie(request);

        Assert.Equal(new DateOnly(2027, 6, 1), serie.DataFim);
        Assert.Equal([3, 4, 5, 6], serie.Saidas.Select(s => s.Data.Month));
    }

    [Fact]
    public async Task T24_RecorrenteComFimNoAnoSeguinte_ParaEmDezembroDoAnoDaDataDeInicio()
    {
        var request = Recorrente("Seguro", 80m, new DateOnly(2027, 11, 1), new DateOnly(2027, 11, 5))
            with { Recorrencia = new RecorrenciaRequest("Mensal", new DateOnly(2028, 5, 1)) };

        var serie = await CriarSerie(request);

        Assert.Equal(new DateOnly(2028, 5, 1), serie.DataFim);
        Assert.Equal([new DateOnly(2027, 11, 5), new DateOnly(2027, 12, 5)], serie.Saidas.Select(s => s.Data));
    }

    /// <summary>B-11: dia de vencimento maior que o último dia do mês vale para o último dia.</summary>
    [Fact]
    public async Task T24_VencimentoNoDia31_EmFevereiroCaiNoUltimoDia()
    {
        var serie = await CriarSerie(Parcelada("Aluguel", 1000m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31)));

        Assert.Equal(
            [new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31)],
            serie.Saidas.Select(s => s.Data));
    }

    // Crédito (RN-08, D-09, D-10): cada saída gerada tem a fatura da data dela.

    [Fact]
    public async Task T24_SerieNoCredito_CadaSaidaRecebeAFaturaDaSuaPropriaData_EAPessoaEhADonaDoCartao()
    {
        var cartao = await GravarCartao(Pessoa.Asafe, diaFechamento: 5, diaVencimento: 12);
        var request = Parcelada("Geladeira", 450m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with
        {
            Forma = FormaPagamento.Credito,
            Pessoa = null,
            CartaoId = cartao.Id,
        };

        var serie = await CriarSerie(request);

        Assert.Equal(Pessoa.Asafe, serie.Pessoa);
        Assert.Equal(cartao.Id, serie.CartaoId);
        // Compra no dia 10, depois do fechamento (dia 5): entra na fatura do mês seguinte, que vence no dia 12.
        Assert.Equal(
            [new DateOnly(2027, 2, 1), new DateOnly(2027, 3, 1), new DateOnly(2027, 4, 1)],
            serie.Saidas.Select(s => s.FaturaReferencia!.Value));
        Assert.Equal(
            [new DateOnly(2027, 2, 12), new DateOnly(2027, 3, 12), new DateOnly(2027, 4, 12)],
            serie.Saidas.Select(s => s.FaturaVencimento!.Value));
        Assert.All(serie.Saidas, s => Assert.Equal(Pessoa.Asafe, s.Responsavel));

        await using var context = database.CreateContext(TimeProvider.System);
        var gravadas = await context.Saidas.OrderBy(s => s.Data).ToListAsync();
        Assert.Equal(serie.Saidas.Select(s => s.FaturaReferencia), gravadas.Select(s => s.FaturaReferencia));
        Assert.Equal(serie.Saidas.Select(s => s.FaturaVencimento), gravadas.Select(s => s.FaturaVencimento));
    }

    [Fact]
    public async Task T24_SerieNoCreditoComCartaoSemDias_FaturaVenceNaDataDeCadaSaida()
    {
        var cartao = await GravarCartao(Pessoa.Ari, diaFechamento: null, diaVencimento: null);
        var request = Parcelada("Celular", 200m, 2, new DateOnly(2027, 12, 1), new DateOnly(2027, 12, 8)) with
        {
            Forma = FormaPagamento.Credito,
            CartaoId = cartao.Id,
        };

        var serie = await CriarSerie(request);

        Assert.Equal([new DateOnly(2027, 12, 1), new DateOnly(2028, 1, 1)], serie.Saidas.Select(s => s.FaturaReferencia!.Value));
        Assert.Equal(serie.Saidas.Select(s => s.Data), serie.Saidas.Select(s => s.FaturaVencimento!.Value));
    }

    [Fact]
    public async Task T24_SerieForaDoCredito_NaoTemFatura()
    {
        var serie = await CriarSerie(Recorrente("Internet", 99.90m, new DateOnly(2027, 11, 1), new DateOnly(2027, 11, 10)));

        Assert.All(serie.Saidas, s => Assert.Null(s.FaturaReferencia));
        Assert.All(serie.Saidas, s => Assert.Null(s.FaturaVencimento));
    }

    // PA-09 e D-14: saída gerada por série não passa pelo SaldoGuard.

    [Fact]
    public async Task T24_SerieQueDeixariaAContaNegativa_EhAceita()
    {
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.Configuracoes.Add(Configuracao.Criar(2027, 0m, 10m));
            await context.SaveChangesAsync();
        }

        var serie = await CriarSerie(Parcelada("Curso", 5000m, 2, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 10)) with
        {
            Pessoa = Pessoa.Asafe,
        });

        Assert.Equal(2, serie.Saidas.Count);
        Assert.Equal(2, (await Listar("?pessoa=2")).Count);
    }

    // Validação (D-33)

    public static TheoryData<SaidaRequest, string> SeriesInvalidas() => new()
    {
        { Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Recorrencia = new RecorrenciaRequest("mensal") }, "recorrencia" },
        { Parcelada("X", 10m, 1, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)), "parcelas" },
        { Parcelada("X", 10m, 0, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)), "parcelas" },
        { Parcelada("X", 10m, -2, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)), "parcelas" },
        { Parcelada("X", 10m, 361, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)), "parcelas" },
        { Parcelada("X", 10m, 2, new DateOnly(9999, 12, 1), new DateOnly(9999, 12, 10)), "parcelas" },
        { Recorrente("X", 10m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Recorrencia = new RecorrenciaRequest(null) }, "recorrencia.tipo" },
        { Recorrente("X", 10m, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Recorrencia = new RecorrenciaRequest("semanal") }, "recorrencia.tipo" },
        { Recorrente("X", 10m, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 10)) with { Recorrencia = new RecorrenciaRequest("mensal", new DateOnly(2027, 2, 28)) }, "recorrencia.fim" },
        { Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Valor = 0m }, "valor" },
        { Parcelada("X", 10.005m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)), "valor" },
        { Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Pessoa = null }, "pessoa" },
        { Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Forma = FormaPagamento.Credito, Pessoa = null }, "cartaoId" },
        { Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { Forma = FormaPagamento.Credito, Pessoa = null, CartaoId = 999 }, "cartaoId" },
        { Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)) with { CategoriaId = 999 }, "categoriaId" },
        { PagaComCofrinho(true, CofrinhoAriDiaADia, null) with { CofrinhoId = null }, "cofrinhoId" },
        { PagaComCofrinho(false, 999, null), "cofrinhoId" },
        { PagaComCofrinho(true, CofrinhoAriDiaADia, Pessoa.Ari), "pessoaCofrinho" },
        { PagaComCofrinho(false, CofrinhoAriDiaADia, null) with { Pessoa = Pessoa.Ari }, "pessoa" },
    };

    [Theory]
    [MemberData(nameof(SeriesInvalidas))]
    public async Task T24_PostSerie_ComCampoInvalido_Devolve400NoCampo_ENadaEhGravado(SaidaRequest request, string campo)
    {
        var problem = await AssertValidacao(await _client.PostAsJsonAsync(Url, request));

        Assert.Contains(campo, problem.Errors.Keys);
        await AssertNadaGravado();
    }

    // Série paga com cofrinho (D-34)

    public static TheoryData<bool> Tipos() => new() { true, false };

    [Theory]
    [MemberData(nameof(Tipos))]
    public async Task T24_SeriePagaComCofrinhoIndividual_GeraSaidasDoCofrinho_ResponsavelEhOTitular_SemSaldoGuard(bool parcelada)
    {
        // O cofrinho tem saldo zero: a série não passa pelo SaldoGuard (PA-09, D-14).
        var serie = await CriarSerie(PagaComCofrinho(parcelada, CofrinhoAriDiaADia, null));

        Assert.Equal(FormaPagamento.Cofrinho, serie.Forma);
        Assert.Equal(CofrinhoAriDiaADia, serie.CofrinhoId);
        Assert.Null(serie.PessoaCofrinho);
        Assert.Null(serie.Pessoa);
        Assert.Equal([11, 12], serie.Saidas.Take(2).Select(s => s.Data.Month));
        Assert.All(serie.Saidas, s =>
        {
            Assert.Equal(FormaPagamento.Cofrinho, s.Forma);
            Assert.Equal(CofrinhoAriDiaADia, s.CofrinhoId);
            Assert.Null(s.PessoaCofrinho);
            Assert.Equal(Pessoa.Ari, s.Responsavel);
            Assert.Equal(serie.Id, s.SerieId);
            Assert.Equal(150m, s.Valor);
        });
        Assert.Equal(serie.Saidas, await Listar("?pessoa=1"));

        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(CofrinhoAriDiaADia, gravada.CofrinhoId);
        Assert.Null(gravada.PessoaCofrinhoCompartilhado);
        Assert.All(await context.Saidas.ToListAsync(), s => Assert.Equal(CofrinhoAriDiaADia, s.CofrinhoId));
    }

    [Theory]
    [MemberData(nameof(Tipos))]
    public async Task T24_SeriePagaComCofrinhoCompartilhado_ComPessoa_GeraSaidasComAPessoa(bool parcelada)
    {
        var serie = await CriarSerie(PagaComCofrinho(parcelada, CofrinhoCompartilhado1, Pessoa.Asafe));

        Assert.Equal(CofrinhoCompartilhado1, serie.CofrinhoId);
        Assert.Equal(Pessoa.Asafe, serie.PessoaCofrinho);
        Assert.All(serie.Saidas, s =>
        {
            Assert.Equal(CofrinhoCompartilhado1, s.CofrinhoId);
            Assert.Equal(Pessoa.Asafe, s.PessoaCofrinho);
            Assert.Equal(Pessoa.Asafe, s.Responsavel);
        });

        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(CofrinhoCompartilhado1, gravada.CofrinhoId);
        Assert.Equal(Pessoa.Asafe, gravada.PessoaCofrinhoCompartilhado);
        Assert.All(await context.Saidas.ToListAsync(), s => Assert.Equal(Pessoa.Asafe, s.PessoaCofrinhoCompartilhado));
    }

    [Theory]
    [MemberData(nameof(Tipos))]
    public async Task T24_SeriePagaComCofrinhoCompartilhado_SemPessoa_Devolve400NaPessoaCofrinho_ENadaEhGravado(bool parcelada)
    {
        var problem = await AssertValidacao(await _client.PostAsJsonAsync(Url, PagaComCofrinho(parcelada, CofrinhoCompartilhado1, null)));

        Assert.Equal(["pessoaCofrinho"], problem.Errors.Keys);
        Assert.Equal(["Informe qual pessoa está pagando com o cofrinho compartilhado."], problem.Errors["pessoaCofrinho"]);
        await AssertNadaGravado();
    }

    [Theory]
    [MemberData(nameof(Tipos))]
    public async Task T24_SeriePagaComCofrinhoDesativado_Devolve422_ENadaEhGravado(bool parcelada)
    {
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            (await context.Cofrinhos.SingleAsync(c => c.Id == CofrinhoAriDiaADia)).Desativar();
            await context.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync(Url, PagaComCofrinho(parcelada, CofrinhoAriDiaADia, null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(SaidaService.CofrinhoDesativadoMessage, problem!.Detail);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task T24_PostSerie_ComCategoriaDesativada_Devolve422_ENadaEhGravado()
    {
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            (await context.Categorias.SingleAsync(c => c.Id == CategoriaCasa)).Desativar();
            await context.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync(Url, Parcelada("X", 10m, 3, new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 10)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(SaidaService.CategoriaDesativadaMessage, problem!.Detail);
        await AssertNadaGravado();
    }

    // Transação (D-33): a série e as saídas são gravadas juntas ou nenhuma.

    public static TheoryData<bool> PagaComCofrinhoOuNao() => new() { false, true };

    [Theory]
    [MemberData(nameof(PagaComCofrinhoOuNao))]
    public async Task T24_FalhaNoMeioDaGravacaoDasParcelas_NaoDeixaNemASerieNemNenhumaParcelaNoBanco(bool comCofrinho)
    {
        var falha = new FalhaSimulada();
        await using var baseFactory = new TestApiFactory(database);
        await using var factory = baseFactory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => FalharNoMeioDaGravacao(services, falha)));
        using (var scope = factory.Services.CreateScope())
        {
            var connectionString = scope.ServiceProvider.GetRequiredService<FinanceiroDbContext>().Database.GetConnectionString();
            Assert.Equal(TestDatabaseFixture.DatabaseName, new MySqlConnectionStringBuilder(connectionString ?? string.Empty).Database);
        }

        using var client = factory.CreateClient();

        var request = Parcelada("Notebook", 300m, 12, new DateOnly(2027, 10, 1), new DateOnly(2027, 10, 20));
        if (comCofrinho)
        {
            request = request with
            {
                Forma = FormaPagamento.Cofrinho,
                Pessoa = null,
                CofrinhoId = CofrinhoCompartilhado1,
                PessoaCofrinho = Pessoa.Ari,
            };
        }

        var response = await client.PostAsJsonAsync(Url, request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        // Antes da falha, a série e 3 parcelas chegaram a ser gravadas (dentro da transação), com o Id real da série.
        Assert.NotEqual(0, falha.SerieId);
        Assert.Equal(3, falha.ParcelasGravadas.Count);
        Assert.All(falha.ParcelasGravadas, p => Assert.NotEqual(0, p.Id));
        Assert.All(falha.ParcelasGravadas, p => Assert.Equal(falha.SerieId, p.SerieId));
        await AssertNadaGravado();
    }

    // Saída única continua como na T-23 (D-31).

    [Fact]
    public async Task T24_PostSemRecorrenciaNemParcelas_ContinuaSendoSaidaUnica_SemSerie()
    {
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.Configuracoes.Add(Configuracao.Criar(2027, 100m, 100m));
            await context.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync(
            Url,
            new SaidaRequest(new DateOnly(2027, 3, 10), CategoriaCasa, "Mercado", 50m, FormaPagamento.Pix, Pessoa.Ari));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saida = await response.Content.ReadFromJsonAsync<SaidaResponse>();
        Assert.Null(saida!.SerieId);
        Assert.Null(saida.NumeroParcela);
        await using var verificacao = database.CreateContext(TimeProvider.System);
        Assert.Equal(0, await verificacao.SeriesSaida.CountAsync());
    }

    // Auxiliares

    private static SaidaRequest Parcelada(string descricao, decimal valor, int parcelas, DateOnly data, DateOnly? vencimento) =>
        new(data, CategoriaCasa, descricao, valor, FormaPagamento.Pix, Pessoa.Ari, Vencimento: vencimento, Parcelas: parcelas);

    private static SaidaRequest Recorrente(string descricao, decimal valor, DateOnly data, DateOnly? vencimento) =>
        new(data, CategoriaCasa, descricao, valor, FormaPagamento.Pix, Pessoa.Ari, Vencimento: vencimento,
            Recorrencia: new RecorrenciaRequest("mensal"));

    /// <summary>Série de R$ 150,00 a partir de novembro de 2027, paga com cofrinho: 3 parcelas ou recorrente sem fim.</summary>
    private static SaidaRequest PagaComCofrinho(bool parcelada, int? cofrinhoId, Pessoa? pessoaCofrinho)
    {
        var request = parcelada
            ? Parcelada("Seguro carro", 150m, 3, new DateOnly(2027, 11, 1), new DateOnly(2027, 11, 20))
            : Recorrente("Seguro carro", 150m, new DateOnly(2027, 11, 1), new DateOnly(2027, 11, 20));
        return request with
        {
            Forma = FormaPagamento.Cofrinho,
            Pessoa = null,
            CofrinhoId = cofrinhoId,
            PessoaCofrinho = pessoaCofrinho,
        };
    }

    private async Task<SerieSaidaResponse> CriarSerie(SaidaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SerieSaidaResponse>())!;
    }

    private async Task<List<SaidaResponse>> Listar(string query = "")
    {
        var response = await _client.GetAsync($"{Url}{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<SaidaResponse>>())!;
    }

    private async Task<Cartao> GravarCartao(Pessoa pessoa, int? diaFechamento, int? diaVencimento)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var cartao = Cartao.Criar($"Cartão {pessoa} {Guid.NewGuid():N}"[..30], pessoa, diaFechamento, diaVencimento);
        context.Cartoes.Add(cartao);
        await context.SaveChangesAsync();
        return cartao;
    }

    private async Task AssertNadaGravado()
    {
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(0, await context.SeriesSaida.CountAsync());
        Assert.Equal(0, await context.Saidas.CountAsync());
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }

    /// <summary>
    /// Troca o <see cref="ISaidaRepository"/> da API por um que grava as 3 primeiras parcelas de verdade e depois falha,
    /// para simular uma queda no meio da gravação da série.
    /// </summary>
    private static void FalharNoMeioDaGravacao(IServiceCollection services, FalhaSimulada falha)
    {
        var original = services.Single(d => d.ServiceType == typeof(ISaidaRepository));
        services.Remove(original);
        services.AddScoped<ISaidaRepository>(provider => new FalhaNoMeioSaidaRepository(
            (ISaidaRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
            falha));
    }

    private sealed class FalhaSimulada
    {
        public int SerieId { get; set; }
        public List<Saida> ParcelasGravadas { get; } = [];
    }

    private sealed class FalhaNoMeioSaidaRepository(ISaidaRepository inner, FalhaSimulada falha) : ISaidaRepository
    {
        public Task AddAsync(Saida entity, CancellationToken cancellationToken = default) =>
            inner.AddAsync(entity, cancellationToken);

        public async Task AddRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default)
        {
            var parcelas = entities.ToList();
            falha.SerieId = parcelas[0].SerieId!.Value;
            await inner.AddRangeAsync(parcelas.Take(3), cancellationToken);
            falha.ParcelasGravadas.AddRange(parcelas.Take(3));
            throw new InvalidOperationException("Falha simulada no meio da gravação das parcelas.");
        }

        public Task<Saida?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            inner.GetByIdAsync(id, cancellationToken);

        public Task<IReadOnlyList<Saida>> ListDaSerieAsync(int serieId, DateOnly aPartirDe, CancellationToken cancellationToken = default) =>
            inner.ListDaSerieAsync(serieId, aPartirDe, cancellationToken);

        public Task UpdateAsync(Saida entity, CancellationToken cancellationToken = default) =>
            inner.UpdateAsync(entity, cancellationToken);

        public Task UpdateRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default) =>
            inner.UpdateRangeAsync(entities, cancellationToken);

        public Task DeleteAsync(Saida entity, CancellationToken cancellationToken = default) =>
            inner.DeleteAsync(entity, cancellationToken);

        public Task DeleteRangeAsync(IEnumerable<Saida> entities, CancellationToken cancellationToken = default) =>
            inner.DeleteRangeAsync(entities, cancellationToken);

        public Task<IReadOnlyList<Saida>> ListAsync(
            DateOnly? de = null,
            DateOnly? ate = null,
            int? categoriaId = null,
            FormaPagamento? forma = null,
            int? cartaoId = null,
            CancellationToken cancellationToken = default) =>
            inner.ListAsync(de, ate, categoriaId, forma, cartaoId, cancellationToken);
    }
}
