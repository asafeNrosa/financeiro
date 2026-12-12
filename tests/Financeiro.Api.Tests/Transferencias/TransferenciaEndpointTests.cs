using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Transferencias;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Transferencias;

/// <summary>
/// T-28: transferências entre Ari e Asafe contra o banco <c>financeiro_test</c> (RF-11, RF-12, RN-05, RN-19, B-07, CA-03,
/// D-29, D-40). A configuração é gravada direto pelo contexto. O saldo da conta, que ainda não tem endpoint (painel, T-30),
/// é calculado com o <see cref="SaldoContaCalculator"/> sobre o que ficou gravado.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class TransferenciaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/transferencias";

    private static readonly DateOnly Marco10 = new(2027, 3, 10);
    private static readonly DateOnly FimDeMarco = new(2027, 3, 31);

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

    // CA-03 (RN-05)

    [Fact]
    public async Task CA03_AriEAsafeCom500_AsafeTransfere300ParaAAri_Ari800Asafe200ETotalContinua1000()
    {
        await GravarConfiguracao(500m, 500m);

        var criada = await Criar(Transferir(Pessoa.Asafe, Pessoa.Ari, 300m));

        Assert.Equal(
            new TransferenciaResponse(criada.Id, Marco10, 300m, "Acerto", SentidoTransferencia.AsafeParaAri, Pessoa.Asafe, Pessoa.Ari),
            criada);
        Assert.Equal(800m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(200m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
        Assert.Equal(1000m, await TotalDoCasal(FimDeMarco));
    }

    [Fact]
    public async Task CA03_EditarEExcluir_TotalDoCasalContinua1000()
    {
        await GravarConfiguracao(500m, 500m);
        var criada = await Criar(Transferir(Pessoa.Asafe, Pessoa.Ari, 300m));

        await Editar(criada.Id, Transferir(Pessoa.Ari, Pessoa.Asafe, 450m));
        Assert.Equal(50m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(950m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
        Assert.Equal(1000m, await TotalDoCasal(FimDeMarco));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{criada.Id}")).StatusCode);
        Assert.Equal(500m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(1000m, await TotalDoCasal(FimDeMarco));
    }

    // B-07

    [Theory]
    [InlineData(Pessoa.Ari)]
    [InlineData(Pessoa.Asafe)]
    public async Task B07_TransferenciaParaAMesmaPessoa_Devolve400NoCampoDestino_ENadaEhGravado(Pessoa pessoa)
    {
        await GravarConfiguracao(500m, 500m);

        var response = await _client.PostAsJsonAsync(Url, Transferir(pessoa, pessoa, 10m));

        var problem = await AssertValidacao(response);
        Assert.Equal(["destino"], problem.Errors.Keys);
        Assert.Equal(["A transferência deve ser entre pessoas diferentes."], problem.Errors["destino"]);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task B07_EditarParaAMesmaPessoa_Devolve400_ENadaMuda()
    {
        await GravarConfiguracao(500m, 500m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 10m));

        var response = await _client.PutAsJsonAsync($"{Url}/{criada.Id}", Transferir(Pessoa.Asafe, Pessoa.Asafe, 10m));

        Assert.Equal(["destino"], (await AssertValidacao(response)).Errors.Keys);
        Assert.Equal([criada], await Listar());
    }

    // RN-19

    [Fact]
    public async Task RN19_SaldoInsuficienteNaContaDeOrigem_Devolve422_ENadaEhGravado()
    {
        await GravarConfiguracao(100m, 1000m);

        var response = await _client.PostAsJsonAsync(Url, Transferir(Pessoa.Ari, Pessoa.Asafe, 100.01m));

        var problem = await AssertRegra(response);
        Assert.Equal("Lançamento recusado: o saldo da conta de Ari ficaria negativo.", problem.Detail);
        await AssertNadaGravado();
        Assert.Equal(100m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    [Fact]
    public async Task RN19_SaldoExato_DeixaAOrigemEmZero_EhAceito()
    {
        await GravarConfiguracao(100m, 0m);

        await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 100m));

        Assert.Equal(0m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(100m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
    }

    /// <summary>D-40: o saldo é o acumulado até o último dia do mês; o mês seguinte não entra.</summary>
    [Fact]
    public async Task RN19_SaldoGuard_ConsideraOsMovimentosAteOFimDoMesDaTransferencia()
    {
        await GravarConfiguracao(0m, 0m);
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.Entradas.Add(Entrada.Criar(FimDeMarco, TipoEntrada.Comissao, 150m, Pessoa.Asafe));
            context.Entradas.Add(Entrada.Criar(new DateOnly(2027, 4, 1), TipoEntrada.Comissao, 999m, Pessoa.Asafe));
            await context.SaveChangesAsync();
        }

        await AssertRegra(await _client.PostAsJsonAsync(Url, Transferir(Pessoa.Asafe, Pessoa.Ari, 150.01m)));
        await Criar(Transferir(Pessoa.Asafe, Pessoa.Ari, 150m));
        Assert.Single(await Listar());
    }

    // RF-12: editar e excluir (D-40)

    /// <summary>D-40: a versão antiga sai do cálculo, então a própria transferência não conta duas vezes.</summary>
    [Fact]
    public async Task RF12_TransferenciaDe100NumaContaDe100_EditadaPara90_EhAceita_SemContarDuasVezes()
    {
        await GravarConfiguracao(100m, 0m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 100m));

        var editada = await Editar(criada.Id, Transferir(Pessoa.Ari, Pessoa.Asafe, 90m) with { Descricao = "  Aluguel  " });

        Assert.Equal(criada with { Valor = 90m, Descricao = "Aluguel" }, editada);
        Assert.Equal([editada], await Listar());
        Assert.Equal(10m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(100m, (await Editar(criada.Id, Transferir(Pessoa.Ari, Pessoa.Asafe, 100m))).Valor);
    }

    [Fact]
    public async Task RF12_EditarParaValorAcimaDoSaldo_Devolve422_ENadaMuda()
    {
        await GravarConfiguracao(100m, 1000m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 60m));

        var response = await _client.PutAsJsonAsync($"{Url}/{criada.Id}", Transferir(Pessoa.Ari, Pessoa.Asafe, 100.01m));

        await AssertRegra(response);
        Assert.Equal([criada], await Listar());
        Assert.Equal(40m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    /// <summary>D-40: trocar o sentido valida a conta de origem nova, com a versão antiga fora do cálculo.</summary>
    [Fact]
    public async Task RF12_TrocarOSentido_ValidaAContaDeOrigemNova()
    {
        await GravarConfiguracao(200m, 0m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 100m));

        // Sem a versão antiga, o Asafe tem 0: transferir 0,01 a partir dele é recusado e nada muda.
        await AssertRegra(await _client.PutAsJsonAsync($"{Url}/{criada.Id}", Transferir(Pessoa.Asafe, Pessoa.Ari, 0.01m)));
        Assert.Equal([criada], await Listar());

        await GravarEntrada(Pessoa.Asafe, 30m);
        var editada = await Editar(criada.Id, Transferir(Pessoa.Asafe, Pessoa.Ari, 30m));

        Assert.Equal(SentidoTransferencia.AsafeParaAri, editada.Sentido);
        Assert.Equal(Pessoa.Asafe, editada.Origem);
        Assert.Equal(Pessoa.Ari, editada.Destino);
        Assert.Equal(230m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(0m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
    }

    /// <summary>D-40: excluir nunca é bloqueado; a conta que recebeu e ficou negativa é alerta (RF-19).</summary>
    [Fact]
    public async Task RF12_ExcluirNuncaEhBloqueado_MesmoComAContaQueRecebeuFicandoNegativa()
    {
        await GravarConfiguracao(100m, 0m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 100m));
        await GravarSaidaPix(Pessoa.Asafe, 100m);
        Assert.Equal(0m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));

        var response = await _client.DeleteAsync($"{Url}/{criada.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertNadaGravado();
        Assert.Equal(-100m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
        Assert.Equal(100m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    /// <summary>D-40: a conta que deixa de receber na edição não é revalidada (alerta, RF-19).</summary>
    [Fact]
    public async Task RF12_EditarDeixandoAContaQueRecebiaNegativa_EhAceito()
    {
        await GravarConfiguracao(100m, 0m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 100m));
        await GravarSaidaPix(Pessoa.Asafe, 100m);

        await Editar(criada.Id, Transferir(Pessoa.Ari, Pessoa.Asafe, 40m));

        Assert.Equal(-60m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
    }

    [Fact]
    public async Task RF12_EditarOuExcluirIdInexistente_Devolve404_AntesDoCorpo()
    {
        await GravarConfiguracao(100m, 100m);
        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 10m));

        var put = await AssertNaoEncontrado(await _client.PutAsJsonAsync($"{Url}/9999", new TransferenciaRequest(null, null, null, null, null)));
        var delete = await AssertNaoEncontrado(await _client.DeleteAsync($"{Url}/9999"));

        Assert.Equal(TransferenciaService.NaoEncontradaMessage, put.Detail);
        Assert.Equal(TransferenciaService.NaoEncontradaMessage, delete.Detail);
        Assert.Equal([criada], await Listar());
    }

    // Corpo e valor (B-03, D-29)

    [Fact]
    public async Task T28_ValorComTresCasasDecimais_Devolve400_ENadaEhGravado()
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await _client.PostAsJsonAsync(Url, Transferir(Pessoa.Ari, Pessoa.Asafe, 10.005m));

        Assert.Equal(["O valor deve ter no máximo 2 casas decimais."], (await AssertValidacao(response)).Errors["valor"]);
        await AssertNadaGravado();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task T28_ValorZeroOuNegativo_Devolve400(double valor)
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await _client.PostAsJsonAsync(Url, Transferir(Pessoa.Ari, Pessoa.Asafe, (decimal)valor));

        Assert.Equal(["valor"], (await AssertValidacao(response)).Errors.Keys);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task T28_CorpoVazio_Devolve400ComTodosOsCampos()
    {
        var response = await _client.PostAsJsonAsync(Url, new TransferenciaRequest(null, null, "   ", null, (Pessoa)3));

        Assert.Equal(["data", "descricao", "destino", "origem", "valor"], (await AssertValidacao(response)).Errors.Keys.Order());
        await AssertNadaGravado();
    }

    [Fact]
    public async Task T28_DescricaoComMaisDe200Caracteres_Devolve400()
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await _client.PostAsJsonAsync(Url, Transferir(Pessoa.Ari, Pessoa.Asafe, 10m) with { Descricao = new string('a', 201) });

        Assert.Equal(["descricao"], (await AssertValidacao(response)).Errors.Keys);
        await AssertNadaGravado();
    }

    /// <summary>D-40 (suposição): data anterior ao ano inicial é aceita, como entradas, saídas e depósitos.</summary>
    [Fact]
    public async Task T28_DataAnteriorAoAnoInicial_EhAceita()
    {
        await GravarConfiguracao(100m, 0m);

        var criada = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 40m) with { Data = new DateOnly(2026, 12, 1) });

        Assert.Equal(new DateOnly(2026, 12, 1), criada.Data);
        Assert.Equal(60m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    // Listagem (D-40)

    [Fact]
    public async Task T28_GetTransferencias_FiltraPorAnoMesEOrigem_OrdenadoPorDataEId()
    {
        await GravarConfiguracao(1000m, 1000m);
        var marcoAri = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 10m));
        var fevereiroAsafe = await Criar(Transferir(Pessoa.Asafe, Pessoa.Ari, 20m) with { Data = new DateOnly(2027, 2, 1) });
        var marcoAsafe = await Criar(Transferir(Pessoa.Asafe, Pessoa.Ari, 30m));
        var ano2028 = await Criar(Transferir(Pessoa.Ari, Pessoa.Asafe, 40m) with { Data = new DateOnly(2028, 1, 5) });

        Assert.Equal([fevereiroAsafe, marcoAri, marcoAsafe, ano2028], await Listar());
        Assert.Equal([fevereiroAsafe, marcoAri, marcoAsafe], await Listar("?ano=2027"));
        Assert.Equal([marcoAri, marcoAsafe], await Listar("?ano=2027&mes=3"));
        Assert.Equal([marcoAri, ano2028], await Listar("?pessoa=1"));
        Assert.Equal([fevereiroAsafe, marcoAsafe], await Listar("?pessoa=2"));
        Assert.Equal([marcoAsafe], await Listar("?ano=2027&mes=3&pessoa=2"));
        Assert.Empty(await Listar("?ano=2029"));
    }

    [Theory]
    [InlineData("?mes=3", "ano")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=0", "ano")]
    [InlineData("?pessoa=3", "pessoa")]
    public async Task T28_GetTransferencias_ComFiltroInvalido_Devolve400(string query, string campo)
    {
        var response = await _client.GetAsync($"{Url}{query}");

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    // Auxiliares

    private static TransferenciaRequest Transferir(Pessoa origem, Pessoa destino, decimal valor) =>
        new(Marco10, valor, "Acerto", origem, destino);

    private async Task<TransferenciaResponse> Criar(TransferenciaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TransferenciaResponse>())!;
    }

    private async Task<TransferenciaResponse> Editar(int id, TransferenciaRequest request)
    {
        var response = await _client.PutAsJsonAsync($"{Url}/{id}", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TransferenciaResponse>())!;
    }

    private async Task<List<TransferenciaResponse>> Listar(string query = "")
    {
        var response = await _client.GetAsync($"{Url}{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<TransferenciaResponse>>())!;
    }

    /// <summary>RN-02 e RN-05: saldo da conta calculado com os movimentos gravados (C-09: nada de saldo é gravado).</summary>
    private async Task<decimal> SaldoDaConta(Pessoa pessoa, DateOnly data)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        var configuracao = await context.Configuracoes.AsNoTracking().SingleAsync();
        return SaldoContaCalculator.Calcular(
            pessoa,
            pessoa == Pessoa.Ari ? configuracao.SaldoInicialContaAri : configuracao.SaldoInicialContaAsafe,
            data,
            await context.Entradas.AsNoTracking().ToListAsync(),
            await context.Saidas.AsNoTracking().ToListAsync(),
            await context.DepositosCofrinho.AsNoTracking().ToListAsync(),
            await context.Transferencias.AsNoTracking().ToListAsync());
    }

    private async Task<decimal> TotalDoCasal(DateOnly data) =>
        await SaldoDaConta(Pessoa.Ari, data) + await SaldoDaConta(Pessoa.Asafe, data);

    private async Task AssertNadaGravado()
    {
        Assert.Empty(await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(0, await context.Transferencias.CountAsync());
    }

    private async Task GravarConfiguracao(decimal saldoAri, decimal saldoAsafe)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Configuracoes.Add(Configuracao.Criar(2027, saldoAri, saldoAsafe));
        await context.SaveChangesAsync();
    }

    private async Task GravarEntrada(Pessoa pessoa, decimal valor)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Entradas.Add(Entrada.Criar(Marco10, TipoEntrada.Comissao, valor, pessoa));
        await context.SaveChangesAsync();
    }

    private async Task GravarSaidaPix(Pessoa pessoa, decimal valor)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Saidas.Add(Saida.Criar(Marco10, 1, "Mercado", valor, FormaPagamento.Pix, pessoa));
        await context.SaveChangesAsync();
    }

    private static async Task<ValidationProblemDetails> AssertValidacao(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        return problem;
    }

    private static async Task<ProblemDetails> AssertNaoEncontrado(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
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
}
