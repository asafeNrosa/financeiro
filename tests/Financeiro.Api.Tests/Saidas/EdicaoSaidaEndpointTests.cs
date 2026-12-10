using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;
using Financeiro.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Financeiro.Api.Tests.Saidas;

/// <summary>
/// T-25: <c>PUT</c> e <c>DELETE /saidas/{id}</c>, com escopo "só esta" ou "esta e as próximas", contra o banco
/// <c>financeiro_test</c> (RF-12, B-06, RN-18, RN-19, PA-09, B-13, D-32, D-35). Usa as categorias e os cofrinhos
/// da carga inicial.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class EdicaoSaidaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/saidas";
    private const int CategoriaCasa = 1;
    private const int CategoriaVeiculos = 2;
    private const int CofrinhoAriDiaADia = 1;
    private const int CofrinhoCompartilhado1 = 6;
    private const string SomenteEsta = "?escopo=somente-esta";
    private const string EstaEProximas = "?escopo=esta-e-proximas";

    private static readonly DateOnly Marco10 = new(2027, 3, 10);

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

    // ---------- Excluir (B-06, D-35) ----------

    [Fact]
    public async Task B06_ExcluirEstaEAsProximas_RemoveAsParcelasSeguintes_EMantemAsAnteriores()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 12, new DateOnly(2027, 10, 1)));
        var quinta = serie.Saidas.Single(s => s.NumeroParcela == 5);

        var response = await _client.DeleteAsync($"{Url}/{quinta.Id}{EstaEProximas}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(serie.Saidas.Where(s => s.NumeroParcela < 5), await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal([1, 2, 3, 4], await context.Saidas.OrderBy(s => s.Data).Select(s => s.NumeroParcela!.Value).ToListAsync());
        Assert.False((await context.SeriesSaida.SingleAsync()).Ativa);
    }

    [Fact]
    public async Task B06_RecorrenteExcluidaEstaEAsProximas_FicaDesativada_ENaoEhGeradaDeNovoNaViradaDeAno()
    {
        var serie = await CriarSerie(Recorrente("Internet", 99.90m, new DateOnly(2027, 1, 1)));
        var marco = serie.Saidas.Single(s => s.Data.Month == 3);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{marco.Id}{EstaEProximas}")).StatusCode);

        Assert.Equal([1, 2], (await Listar()).Select(s => s.Data.Month));
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.False(gravada.Ativa);
        Assert.Null(gravada.DataFim);
        // RN-18: a virada de 2028 (T-35) estende só recorrentes ativas; a série desativada não gera nada.
        Assert.Empty(GeradorDeSeries.Gerar(gravada, ateAno: 2028, aPartirDe: new DateOnly(2028, 1, 1)));
    }

    [Fact]
    public async Task B06_ExcluirEstaEAsProximasDesdeAPrimeira_RemoveTodas_EDesativaASerie()
    {
        var serie = await CriarSerie(Recorrente("Internet", 99.90m, new DateOnly(2027, 1, 1)));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{serie.Saidas[0].Id}{EstaEProximas}")).StatusCode);

        Assert.Empty(await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.False((await context.SeriesSaida.SingleAsync()).Ativa);
    }

    [Theory]
    [InlineData(SomenteEsta)]
    [InlineData("")]
    public async Task B06_ExcluirSomenteEsta_OuSemEscopo_RemoveSoAOcorrencia_EASerieContinuaAtiva(string escopo)
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 4, new DateOnly(2027, 1, 1)));
        var segunda = serie.Saidas[1];

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{segunda.Id}{escopo}")).StatusCode);

        Assert.Equal([1, 3, 4], (await Listar()).Select(s => s.NumeroParcela!.Value));
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.True((await context.SeriesSaida.SingleAsync()).Ativa);
    }

    [Fact]
    public async Task RF12_ExcluirSaidaUnica_Devolve204_ESomeDaLista()
    {
        await GravarConfiguracao(500m, 500m);
        var outra = await Criar(Pix(Pessoa.Ari, 20m));
        var saida = await Criar(Pix(Pessoa.Ari, 50m));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{saida.Id}")).StatusCode);

        Assert.Equal([outra], await Listar());
    }

    /// <summary>D-32: excluir nunca é bloqueado, nem com a conta negativa depois da exclusão.</summary>
    [Fact]
    public async Task RF12_ExcluirNuncaEhBloqueado_MesmoComAContaNegativa()
    {
        await GravarConfiguracao(0m, 100m);
        var unica = await Criar(Pix(Pessoa.Asafe, 100m));
        // Série não passa pelo SaldoGuard (PA-09): a conta do Asafe fica negativa em março.
        await CriarSerie(Parcelada("Curso", 500m, 2, new DateOnly(2027, 3, 1)) with { Pessoa = Pessoa.Asafe });
        await AssertRegra(await _client.PostAsJsonAsync(Url, Pix(Pessoa.Asafe, 1m)));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{unica.Id}")).StatusCode);

        Assert.DoesNotContain(await Listar(), s => s.Id == unica.Id);
    }

    [Fact]
    public async Task RF12_ExcluirOcorrenciaDeSerieComEstaEAsProximas_MesmoComAContaNegativa_Devolve204()
    {
        await GravarConfiguracao(0m, 0m);
        var serie = await CriarSerie(Parcelada("Curso", 500m, 3, new DateOnly(2027, 3, 1)));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{serie.Saidas[1].Id}{EstaEProximas}")).StatusCode);

        Assert.Single(await Listar());
    }

    // ---------- Editar saída única (D-32, D-35) ----------

    [Fact]
    public async Task RF12_EditarSaidaUnica_QueDeixariaOSaldoNegativo_Devolve422_ENadaMuda()
    {
        await GravarConfiguracao(0m, 100m);
        var saida = await Criar(Pix(Pessoa.Asafe, 60m));

        var response = await _client.PutAsJsonAsync($"{Url}/{saida.Id}", Pix(Pessoa.Asafe, 100.01m) with { Descricao = "Outra" });

        var problem = await AssertRegra(response);
        Assert.Equal("Lançamento recusado: o saldo da conta de Asafe ficaria negativo.", problem.Detail);
        Assert.Equal([saida], await Listar());
    }

    [Theory]
    [InlineData(90)]
    [InlineData(100)]
    public async Task RF12_EditarSaidaUnica_NaoContaAPropriaSaidaDuasVezes(int novoValor)
    {
        await GravarConfiguracao(0m, 100m);
        var saida = await Criar(Pix(Pessoa.Asafe, 100m));

        var editada = await Editar(saida.Id, Pix(Pessoa.Asafe, novoValor) with { Descricao = "Mercado do mês" });

        Assert.Equal(saida.Id, editada.Id);
        Assert.Equal(novoValor, editada.Valor);
        Assert.Equal("Mercado do mês", editada.Descricao);
        Assert.Equal([editada], await Listar());
    }

    [Fact]
    public async Task RF12_EditarSaidaUnica_ParaOutraPessoaEOutroMes_RevalidaAContaNova()
    {
        await GravarConfiguracao(50m, 100m);
        var saida = await Criar(Pix(Pessoa.Asafe, 80m));

        await AssertRegra(await _client.PutAsJsonAsync($"{Url}/{saida.Id}", Pix(Pessoa.Ari, 80m)));

        var editada = await Editar(saida.Id, Pix(Pessoa.Ari, 50m) with { Data = new DateOnly(2027, 5, 2) });
        Assert.Equal(Pessoa.Ari, editada.Responsavel);
        Assert.Equal(new DateOnly(2027, 5, 2), editada.Data);
    }

    [Fact]
    public async Task RF12_EditarSaidaUnicaPagaComCofrinho_NaoContaDuasVezes_EBloqueiaOSaldoNegativoDoCofrinho()
    {
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.DepositosCofrinho.Add(DepositoCofrinho.Criar(new DateOnly(2027, 1, 5), 100m, CofrinhoAriDiaADia, Pessoa.Ari));
            await context.SaveChangesAsync();
        }

        var saida = await Criar(Cofrinho(CofrinhoAriDiaADia, 100m, null));

        Assert.Equal(90m, (await Editar(saida.Id, Cofrinho(CofrinhoAriDiaADia, 90m, null))).Valor);
        await AssertRegra(await _client.PutAsJsonAsync($"{Url}/{saida.Id}", Cofrinho(CofrinhoAriDiaADia, 100.01m, null)));
        Assert.Equal(90m, (await Listar()).Single().Valor);
    }

    /// <summary>PA-09: compra no crédito continua isenta do SaldoGuard na edição.</summary>
    [Fact]
    public async Task RF12_EditarCompraNoCredito_SemSaldo_EhAceita()
    {
        var cartao = await GravarCartao(Pessoa.Ari, null, null);
        var saida = await Criar(Credito(cartao.Id, 10m));

        Assert.Equal(5000m, (await Editar(saida.Id, Credito(cartao.Id, 5000m))).Valor);
    }

    [Fact]
    public async Task RF12_EditarCredito_MudandoAData_RecalculaAFaturaDaPropriaCompra()
    {
        var cartao = await GravarCartao(Pessoa.Ari, diaFechamento: 5, diaVencimento: 12);
        var saida = await Criar(Credito(cartao.Id, 10m) with { Data = new DateOnly(2027, 3, 3) });
        Assert.Equal(new DateOnly(2027, 3, 1), saida.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 3, 12), saida.FaturaVencimento);

        // Dia 10 é depois do fechamento (dia 5): a compra passa para a fatura de abril.
        var editada = await Editar(saida.Id, Credito(cartao.Id, 10m) with { Data = Marco10 });

        Assert.Equal(new DateOnly(2027, 4, 1), editada.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 4, 12), editada.FaturaVencimento);
    }

    [Fact]
    public async Task RF12_EditarCredito_MudandoOCartao_RecalculaAFaturaComOCartaoNovo()
    {
        var cartaoA = await GravarCartao(Pessoa.Ari, diaFechamento: 5, diaVencimento: 12);
        var cartaoB = await GravarCartao(Pessoa.Asafe, diaFechamento: 20, diaVencimento: 2);
        var saida = await Criar(Credito(cartaoA.Id, 10m));

        var editada = await Editar(saida.Id, Credito(cartaoB.Id, 10m));

        // Cartão B: compra no dia 10, antes do fechamento (dia 20), fatura de março, que vence em 2 de abril.
        Assert.Equal(cartaoB.Id, editada.CartaoId);
        Assert.Equal(Pessoa.Asafe, editada.Pessoa);
        Assert.Equal(new DateOnly(2027, 3, 1), editada.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 4, 2), editada.FaturaVencimento);
    }

    /// <summary>B-13: sem mudar a data nem o cartão, a fatura gravada fica, mesmo que os dias do cartão tenham mudado.</summary>
    [Fact]
    public async Task RF12_EditarCredito_SemMudarDataNemCartao_MantemAFaturaGravada()
    {
        var cartao = await GravarCartao(Pessoa.Ari, diaFechamento: 5, diaVencimento: 12);
        var saida = await Criar(Credito(cartao.Id, 10m));
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            (await context.Cartoes.SingleAsync(c => c.Id == cartao.Id)).Editar(cartao.Nome, Pessoa.Ari, 25, 3);
            await context.SaveChangesAsync();
        }

        var editada = await Editar(saida.Id, Credito(cartao.Id, 15m) with { Descricao = "Farmácia e perfumaria" });

        Assert.Equal(15m, editada.Valor);
        Assert.Equal(saida.FaturaReferencia, editada.FaturaReferencia);
        Assert.Equal(saida.FaturaVencimento, editada.FaturaVencimento);
    }

    [Fact]
    public async Task RF12_EditarCredito_ParaPix_LimpaCartaoEFatura()
    {
        await GravarConfiguracao(100m, 100m);
        var cartao = await GravarCartao(Pessoa.Ari, 5, 12);
        var saida = await Criar(Credito(cartao.Id, 10m));

        var editada = await Editar(saida.Id, Pix(Pessoa.Ari, 10m));

        Assert.Equal(FormaPagamento.Pix, editada.Forma);
        Assert.Null(editada.CartaoId);
        Assert.Null(editada.FaturaReferencia);
        Assert.Null(editada.FaturaVencimento);
    }

    [Fact]
    public async Task RF12_EditarSaidaUnica_ComEscopoEstaEAsProximas_ValeComoSoEsta()
    {
        await GravarConfiguracao(100m, 100m);
        var outra = await Criar(Pix(Pessoa.Ari, 10m) with { Data = new DateOnly(2027, 4, 1) });
        var saida = await Criar(Pix(Pessoa.Ari, 10m));

        var response = await _client.PutAsJsonAsync($"{Url}/{saida.Id}{EstaEProximas}", Pix(Pessoa.Ari, 20m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([20m, 10m], (await Listar()).Select(s => s.Valor));
        Assert.Contains(outra, await Listar());
    }

    // ---------- Desativadas (B-04, B-05, D-35) ----------

    [Fact]
    public async Task RF12_EditarTrocandoParaCategoriaDesativada_Devolve422_EManterADesativadaEhAceito()
    {
        await GravarConfiguracao(100m, 100m);
        var saida = await Criar(Pix(Pessoa.Ari, 10m));
        await DesativarCategoria(CategoriaVeiculos);

        var trocando = await _client.PutAsJsonAsync($"{Url}/{saida.Id}", Pix(Pessoa.Ari, 10m) with { CategoriaId = CategoriaVeiculos });
        Assert.Equal(SaidaService.CategoriaDesativadaMessage, (await AssertRegra(trocando)).Detail);

        await DesativarCategoria(CategoriaCasa);
        Assert.Equal(11m, (await Editar(saida.Id, Pix(Pessoa.Ari, 11m))).Valor);
    }

    [Fact]
    public async Task RF12_EditarTrocandoParaCofrinhoDesativado_Devolve422()
    {
        await GravarConfiguracao(100m, 100m);
        var saida = await Criar(Pix(Pessoa.Ari, 10m));
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            (await context.Cofrinhos.SingleAsync(c => c.Id == CofrinhoAriDiaADia)).Desativar();
            await context.SaveChangesAsync();
        }

        var response = await _client.PutAsJsonAsync($"{Url}/{saida.Id}", Cofrinho(CofrinhoAriDiaADia, 10m, null));

        Assert.Equal(SaidaService.CofrinhoDesativadoMessage, (await AssertRegra(response)).Detail);
    }

    // ---------- Editar saída de série (D-35) ----------

    [Fact]
    public async Task RF12_EditarSerieSomenteEsta_AlteraSoAOcorrencia_EASerieNaoMuda()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 5, new DateOnly(2027, 1, 1)));
        var terceira = serie.Saidas[2];

        var editada = await Editar(terceira.Id, ComoEdicao(terceira, valor: 350m, descricao: "Notebook (juros)"), SomenteEsta);

        Assert.Equal(350m, editada.Valor);
        Assert.Equal("Notebook (juros)", editada.Descricao);
        Assert.Equal(serie.Id, editada.SerieId);
        Assert.Equal(3, editada.NumeroParcela);
        Assert.Equal([300m, 300m, 350m, 300m, 300m], (await Listar()).Select(s => s.Valor));
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(300m, gravada.Valor);
        Assert.Equal("Notebook", gravada.Descricao);
        Assert.True(gravada.Ativa);
    }

    [Fact]
    public async Task RF12_EditarSerieSemEscopo_ValeComoSoEsta()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 3, new DateOnly(2027, 1, 1)));

        await Editar(serie.Saidas[0].Id, ComoEdicao(serie.Saidas[0], valor: 1m));

        Assert.Equal([1m, 300m, 300m], (await Listar()).Select(s => s.Valor));
    }

    [Fact]
    public async Task B06_EditarSerieEstaEAsProximas_AlteraEstaEAsSeguintes_MantemAsAnteriores_EAtualizaASerie()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 5, new DateOnly(2027, 1, 1)));
        var terceira = serie.Saidas[2];

        var editada = await Editar(
            terceira.Id,
            ComoEdicao(terceira, valor: 280m, descricao: "Notebook renegociado") with { CategoriaId = CategoriaVeiculos },
            EstaEProximas);

        Assert.Equal(280m, editada.Valor);
        var lista = await Listar();
        Assert.Equal([300m, 300m, 280m, 280m, 280m], lista.Select(s => s.Valor));
        Assert.Equal(["Notebook", "Notebook", "Notebook renegociado", "Notebook renegociado", "Notebook renegociado"], lista.Select(s => s.Descricao));
        Assert.Equal([CategoriaCasa, CategoriaCasa, CategoriaVeiculos, CategoriaVeiculos, CategoriaVeiculos], lista.Select(s => s.CategoriaId));
        Assert.Equal(serie.Saidas.Select(s => s.Data), lista.Select(s => s.Data));
        Assert.All(lista, s => Assert.Equal(serie.Id, s.SerieId));

        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(280m, gravada.Valor);
        Assert.Equal("Notebook renegociado", gravada.Descricao);
        Assert.Equal(CategoriaVeiculos, gravada.CategoriaId);
        Assert.Equal(5, gravada.TotalParcelas);
        Assert.Equal(new DateOnly(2027, 1, 1), gravada.DataInicio);
        Assert.True(gravada.Ativa);
    }

    [Fact]
    public async Task B06_EditarRecorrenteEstaEAsProximas_ParaCredito_CadaOcorrenciaTemAFaturaDaSuaData()
    {
        var cartao = await GravarCartao(Pessoa.Asafe, diaFechamento: 5, diaVencimento: 12);
        var serie = await CriarSerie(Recorrente("Internet", 99.90m, new DateOnly(2027, 9, 1)));
        var outubro = serie.Saidas[1];

        await Editar(outubro.Id, ComoEdicao(outubro) with { Forma = FormaPagamento.Credito, Pessoa = null, CartaoId = cartao.Id }, EstaEProximas);

        var lista = await Listar();
        Assert.Equal(FormaPagamento.Pix, lista[0].Forma);
        Assert.Null(lista[0].FaturaReferencia);
        Assert.Equal([new DateOnly(2027, 11, 1), new DateOnly(2027, 12, 1), new DateOnly(2028, 1, 1)], lista.Skip(1).Select(s => s.FaturaReferencia!.Value));
        Assert.All(lista.Skip(1), s => Assert.Equal(Pessoa.Asafe, s.Responsavel));
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(FormaPagamento.Credito, gravada.Forma);
        Assert.Equal(cartao.Id, gravada.CartaoId);
        Assert.Equal(Pessoa.Asafe, gravada.Pessoa);
    }

    /// <summary>PA-09: saída de série continua isenta do SaldoGuard na edição.</summary>
    [Fact]
    public async Task RF12_EditarOcorrenciaDeSerie_SemSaldo_EhAceita()
    {
        await GravarConfiguracao(0m, 0m);
        var serie = await CriarSerie(Parcelada("Curso", 10m, 2, new DateOnly(2027, 3, 1)));

        Assert.Equal(9000m, (await Editar(serie.Saidas[0].Id, ComoEdicao(serie.Saidas[0], valor: 9000m), EstaEProximas)).Valor);
    }

    [Fact]
    public async Task RF12_EditarSerieParaCofrinhoCompartilhadoSemPessoa_Devolve400_ENadaMuda()
    {
        var serie = await CriarSerie(Parcelada("Seguro", 100m, 3, new DateOnly(2027, 1, 1)));
        var antes = await Listar();

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{serie.Saidas[0].Id}{EstaEProximas}",
            ComoEdicao(serie.Saidas[0]) with { Forma = FormaPagamento.Cofrinho, Pessoa = null, CofrinhoId = CofrinhoCompartilhado1 });

        Assert.Equal(["pessoaCofrinho"], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal(antes, await Listar());
    }

    [Fact]
    public async Task RF12_EditarSerieParaCofrinhoCompartilhadoComPessoa_EstaEAsProximas()
    {
        var serie = await CriarSerie(Parcelada("Seguro", 100m, 3, new DateOnly(2027, 1, 1)));

        await Editar(
            serie.Saidas[1].Id,
            ComoEdicao(serie.Saidas[1]) with
            {
                Forma = FormaPagamento.Cofrinho, Pessoa = null, CofrinhoId = CofrinhoCompartilhado1, PessoaCofrinho = Pessoa.Asafe,
            },
            EstaEProximas);

        var lista = await Listar();
        Assert.Equal([null, CofrinhoCompartilhado1, CofrinhoCompartilhado1], lista.Select(s => s.CofrinhoId));
        Assert.Equal([Pessoa.Ari, Pessoa.Asafe, Pessoa.Asafe], lista.Select(s => s.Responsavel));
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(CofrinhoCompartilhado1, gravada.CofrinhoId);
        Assert.Equal(Pessoa.Asafe, gravada.PessoaCofrinhoCompartilhado);
        Assert.Null(gravada.Pessoa);
    }

    public static TheoryData<string, string> EdicoesDeSerieInvalidas() => new()
    {
        { "data", "data" },
        { "vencimento", "vencimento" },
        { "recorrencia", "recorrencia" },
        { "parcelas", "parcelas" },
    };

    [Theory]
    [MemberData(nameof(EdicoesDeSerieInvalidas))]
    public async Task RF12_EditarSerie_MudandoDataVencimentoRecorrenciaOuParcelas_Devolve400_ENadaMuda(string mudanca, string campo)
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 3, new DateOnly(2027, 1, 1)));
        var primeira = serie.Saidas[0];
        var request = ComoEdicao(primeira, valor: 1m);
        request = mudanca switch
        {
            "data" => request with { Data = primeira.Data.AddDays(1) },
            "vencimento" => request with { Vencimento = null },
            "recorrencia" => request with { Recorrencia = new RecorrenciaRequest("mensal") },
            _ => request with { Parcelas = 6 },
        };

        var response = await _client.PutAsJsonAsync($"{Url}/{primeira.Id}{EstaEProximas}", request);

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal(serie.Saidas, await Listar());
    }

    // ---------- 400 e 404 (D-19, D-35) ----------

    [Fact]
    public async Task RF12_EscopoInvalido_Devolve400_ENadaMuda()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 3, new DateOnly(2027, 1, 1)));
        var id = serie.Saidas[0].Id;

        Assert.Equal(["escopo"], (await AssertValidacao(await _client.DeleteAsync($"{Url}/{id}?escopo=todas"))).Errors.Keys);
        Assert.Equal(["escopo"], (await AssertValidacao(
            await _client.PutAsJsonAsync($"{Url}/{id}?escopo=todas", ComoEdicao(serie.Saidas[0], valor: 1m)))).Errors.Keys);
        Assert.Equal(serie.Saidas, await Listar());
    }

    [Fact]
    public async Task RF12_EditarSaidaUnica_ComValorInvalido_Devolve400()
    {
        await GravarConfiguracao(100m, 100m);
        var saida = await Criar(Pix(Pessoa.Ari, 10m));

        var response = await _client.PutAsJsonAsync($"{Url}/{saida.Id}", Pix(Pessoa.Ari, 10.005m));

        Assert.Equal(["valor"], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal([saida], await Listar());
    }

    [Fact]
    public async Task RF12_IdInexistente_Devolve404NoPutENoDelete()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/999999")).StatusCode);
        var put = await _client.PutAsJsonAsync($"{Url}/999999", Pix(Pessoa.Ari, 10m));
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(SaidaService.NaoEncontradaMessage, (await put.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    // ---------- Transação (D-33, D-35) ----------

    [Fact]
    public async Task RF12_FalhaNoMeioDeExcluirEstaEAsProximas_NaoExcluiNada_EASerieContinuaAtiva()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 6, new DateOnly(2027, 1, 1)));
        using var client = CriarClienteQueFalhaAoGravarASerie(out var factory);
        await using var _ = factory;

        var response = await client.DeleteAsync($"{Url}/{serie.Saidas[2].Id}{EstaEProximas}");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(serie.Saidas, await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.True((await context.SeriesSaida.SingleAsync()).Ativa);
    }

    [Fact]
    public async Task RF12_FalhaNoMeioDeEditarEstaEAsProximas_NaoAlteraNenhumaOcorrencia_NemASerie()
    {
        var serie = await CriarSerie(Parcelada("Notebook", 300m, 6, new DateOnly(2027, 1, 1)));
        using var client = CriarClienteQueFalhaAoGravarASerie(out var factory);
        await using var _ = factory;

        var response = await client.PutAsJsonAsync(
            $"{Url}/{serie.Saidas[2].Id}{EstaEProximas}", ComoEdicao(serie.Saidas[2], valor: 1m, descricao: "Nunca"));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(serie.Saidas, await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.SeriesSaida.SingleAsync();
        Assert.Equal(300m, gravada.Valor);
        Assert.Equal("Notebook", gravada.Descricao);
    }

    // ---------- Auxiliares ----------

    private static SaidaRequest Pix(Pessoa pessoa, decimal valor) =>
        new(Marco10, CategoriaCasa, "Mercado", valor, FormaPagamento.Pix, pessoa);

    private static SaidaRequest Credito(int cartaoId, decimal valor) =>
        new(Marco10, CategoriaCasa, "Farmácia", valor, FormaPagamento.Credito, CartaoId: cartaoId);

    private static SaidaRequest Cofrinho(int cofrinhoId, decimal valor, Pessoa? pessoaCofrinho) =>
        new(Marco10, CategoriaCasa, "Passagem", valor, FormaPagamento.Cofrinho, CofrinhoId: cofrinhoId, PessoaCofrinho: pessoaCofrinho);

    private static SaidaRequest Parcelada(string descricao, decimal valor, int parcelas, DateOnly data) =>
        new(data, CategoriaCasa, descricao, valor, FormaPagamento.Pix, Pessoa.Ari, Vencimento: data.AddDays(9), Parcelas: parcelas);

    private static SaidaRequest Recorrente(string descricao, decimal valor, DateOnly data) =>
        new(data, CategoriaCasa, descricao, valor, FormaPagamento.Pix, Pessoa.Ari, Vencimento: data.AddDays(9),
            Recorrencia: new RecorrenciaRequest("mensal"));

    /// <summary>Corpo de edição de uma ocorrência de série: a data e o vencimento dela, e os demais campos como estão.</summary>
    private static SaidaRequest ComoEdicao(SaidaResponse ocorrencia, decimal? valor = null, string? descricao = null) =>
        new(ocorrencia.Data, ocorrencia.CategoriaId, descricao ?? ocorrencia.Descricao, valor ?? ocorrencia.Valor, ocorrencia.Forma,
            ocorrencia.Pessoa, ocorrencia.CartaoId, ocorrencia.CofrinhoId, ocorrencia.PessoaCofrinho, ocorrencia.Vencimento);

    private async Task<SaidaResponse> Criar(SaidaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
    }

    private async Task<SerieSaidaResponse> CriarSerie(SaidaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SerieSaidaResponse>())!;
    }

    private async Task<SaidaResponse> Editar(int id, SaidaRequest request, string escopo = "")
    {
        var response = await _client.PutAsJsonAsync($"{Url}/{id}{escopo}", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
    }

    private async Task<List<SaidaResponse>> Listar()
    {
        var response = await _client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<SaidaResponse>>())!;
    }

    private async Task GravarConfiguracao(decimal saldoAri, decimal saldoAsafe)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Configuracoes.Add(Configuracao.Criar(2027, saldoAri, saldoAsafe));
        await context.SaveChangesAsync();
    }

    private async Task<Cartao> GravarCartao(Pessoa pessoa, int? diaFechamento, int? diaVencimento)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var cartao = Cartao.Criar($"Cartão {pessoa} {Guid.NewGuid():N}"[..30], pessoa, diaFechamento, diaVencimento);
        context.Cartoes.Add(cartao);
        await context.SaveChangesAsync();
        return cartao;
    }

    private async Task DesativarCategoria(int id)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        (await context.Categorias.SingleAsync(c => c.Id == id)).Desativar();
        await context.SaveChangesAsync();
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }

    private static async Task<ProblemDetails> AssertRegra(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }

    /// <summary>
    /// API em que gravar a série falha depois de as ocorrências já terem sido gravadas (dentro da transação),
    /// para simular uma queda no meio da operação.
    /// </summary>
    private HttpClient CriarClienteQueFalhaAoGravarASerie(out WebApplicationFactory<Program> factory)
    {
        factory = new TestApiFactory(database).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var original = services.Single(d => d.ServiceType == typeof(ISerieSaidaRepository));
            services.Remove(original);
            services.AddScoped<ISerieSaidaRepository>(provider => new FalhaAoGravarSerieRepository(
                (ISerieSaidaRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!)));
        }));

        using (var scope = factory.Services.CreateScope())
        {
            var connectionString = scope.ServiceProvider.GetRequiredService<FinanceiroDbContext>().Database.GetConnectionString();
            Assert.Equal(TestDatabaseFixture.DatabaseName, new MySqlConnectionStringBuilder(connectionString ?? string.Empty).Database);
        }

        return factory.CreateClient();
    }

    private sealed class FalhaAoGravarSerieRepository(ISerieSaidaRepository inner) : ISerieSaidaRepository
    {
        public Task AddAsync(SerieSaida entity, CancellationToken cancellationToken = default) =>
            inner.AddAsync(entity, cancellationToken);

        public Task<SerieSaida?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            inner.GetByIdAsync(id, cancellationToken);

        public async Task UpdateAsync(SerieSaida entity, CancellationToken cancellationToken = default)
        {
            await inner.UpdateAsync(entity, cancellationToken);
            throw new InvalidOperationException("Falha simulada depois de gravar as ocorrências e a série.");
        }
    }
}
