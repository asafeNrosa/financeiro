using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Depositos;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Depositos;

/// <summary>
/// T-27: depósito em cofrinho contra o banco <c>financeiro_test</c> (RF-10, RF-12, RF-13, RN-03, RN-19, RN-20, PA-07,
/// CA-01, CA-26, D-29, D-38, D-39). Usa os 8 cofrinhos da carga inicial. A configuração e as entradas são gravadas
/// direto pelo contexto. O saldo da conta, que ainda não tem endpoint (painel, T-30), é calculado com o
/// <see cref="SaldoContaCalculator"/> sobre o que ficou gravado.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class DepositoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string ListUrl = "/api/depositos";
    private const int CofrinhoAriDiaADia = 1;
    private const int CofrinhoAriGuardado = 3;
    private const int CofrinhoAsafeCarro = 4;
    private const int CofrinhoCompartilhado1 = 6;
    private const int CofrinhoCompartilhado2 = 8;
    private static readonly int[] TodosOsCofrinhos = [1, 2, 3, 4, 5, 6, 7, 8];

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

    // CA-01 (RN-03)

    [Fact]
    public async Task CA01_ContaDaAriCom1000_GuardaR200NoCofrinhoGuardado_Conta800Cofrinho200EPatrimonioContinua1000()
    {
        await GravarConfiguracao(1000m, 0m);
        Assert.Equal(0m, await SaldoDoCofrinho(CofrinhoAriGuardado, FimDeMarco));
        var patrimonioAntes = await Patrimonio(FimDeMarco);
        Assert.Equal(1000m, patrimonioAntes);

        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 200m, Pessoa.Ari));

        Assert.Equal(new DepositoResponse(criado.Id, Marco10, 200m, CofrinhoAriGuardado, Pessoa.Ari), criado);
        Assert.Equal(800m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(200m, await SaldoDoCofrinho(CofrinhoAriGuardado, FimDeMarco));
        Assert.Equal(1000m, await Patrimonio(FimDeMarco));
    }

    // CA-26 (RN-20, RF-13, PA-07)

    [Fact]
    public async Task CA26_DepositoDe100NoCompartilhadoSemConta_Devolve400_ENadaEhGravado()
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await Post(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 100m, null));

        var problem = await AssertValidacao(response);
        Assert.Equal(["contaOrigem"], problem.Errors.Keys);
        Assert.Equal([DepositoCofrinho.ContaOrigemObrigatoriaMessage], problem.Errors["contaOrigem"]);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task CA26_DepositoDe100NoCompartilhadoComContaDaAri_ContaDaAriDiminui100()
    {
        await GravarConfiguracao(1000m, 1000m);

        var criado = await Criar(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 100m, Pessoa.Ari));

        Assert.Equal(Pessoa.Ari, criado.ContaOrigem);
        Assert.Equal(900m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(1000m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
        Assert.Equal(100m, await SaldoDoCofrinho(CofrinhoCompartilhado1, FimDeMarco));
        Assert.Equal(2000m, await Patrimonio(FimDeMarco));
    }

    [Fact]
    public async Task CA26_DepositoNoCompartilhadoComContaDoAsafe_SaiDaContaDoAsafe()
    {
        await GravarConfiguracao(1000m, 1000m);

        await Criar(CofrinhoCompartilhado2, new DepositoRequest(Marco10, 100m, Pessoa.Asafe));

        Assert.Equal(1000m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(900m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
    }

    // RN-19: saldo insuficiente na conta de origem

    [Fact]
    public async Task T27_SaldoInsuficienteNaConta_Devolve422_ENadaEhGravado()
    {
        await GravarConfiguracao(100m, 1000m);

        var response = await Post(CofrinhoAriGuardado, new DepositoRequest(Marco10, 100.01m, Pessoa.Ari));

        var problem = await AssertRegra(response);
        Assert.Equal("Lançamento recusado: o saldo da conta de Ari ficaria negativo.", problem.Detail);
        await AssertNadaGravado();
        Assert.Equal(100m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    [Fact]
    public async Task T27_SaldoExato_DeixaAContaEmZero_EhAceito()
    {
        await GravarConfiguracao(100m, 0m);

        await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 100m, null));

        Assert.Equal(0m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Single(await Listar());
        await AssertRegra(await Post(CofrinhoAriGuardado, new DepositoRequest(Marco10, 0.01m, null)));
        Assert.Single(await Listar());
    }

    /// <summary>D-31 e D-38: o saldo é o acumulado até o último dia do mês do depósito; o mês seguinte não entra.</summary>
    [Fact]
    public async Task T27_SaldoGuard_ConsideraOsMovimentosAteOFimDoMesDoDeposito()
    {
        await GravarConfiguracao(0m, 0m);
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.Entradas.Add(Entrada.Criar(FimDeMarco, TipoEntrada.Comissao, 150m, Pessoa.Asafe));
            context.Entradas.Add(Entrada.Criar(new DateOnly(2027, 4, 1), TipoEntrada.Comissao, 999m, Pessoa.Asafe));
            await context.SaveChangesAsync();
        }

        await AssertRegra(await Post(CofrinhoAsafeCarro, new DepositoRequest(Marco10, 150.01m, null)));
        await Criar(CofrinhoAsafeCarro, new DepositoRequest(Marco10, 150m, null));
        Assert.Single(await Listar());
    }

    /// <summary>A conta da outra pessoa não paga o depósito: o saldo é só o da conta de origem.</summary>
    [Fact]
    public async Task T27_SaldoDaOutraPessoa_NaoCobreODeposito()
    {
        await GravarConfiguracao(0m, 1000m);

        await AssertRegra(await Post(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 1m, Pessoa.Ari)));
        await AssertNadaGravado();
    }

    // Cofrinho da rota

    [Fact]
    public async Task T27_CofrinhoDesativado_Devolve422_ENadaEhGravado()
    {
        await GravarConfiguracao(1000m, 1000m);
        Assert.Equal(HttpStatusCode.NoContent,
            (await _client.PostAsync($"/api/cofrinhos/{CofrinhoAriGuardado}/desativar", null)).StatusCode);

        var response = await Post(CofrinhoAriGuardado, new DepositoRequest(Marco10, 10m, Pessoa.Ari));

        var problem = await AssertRegra(response);
        Assert.Equal(DepositoService.CofrinhoDesativadoMessage, problem.Detail);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task RF12_CofrinhoInexistente_Devolve404_ENadaEhGravado()
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await Post(9999, new DepositoRequest(Marco10, 10m, Pessoa.Ari));

        var problem = await AssertNaoEncontrado(response);
        Assert.Equal(DepositoService.CofrinhoInexistenteMessage, problem.Detail);
        await AssertNadaGravado();
    }

    // Cofrinho individual: a origem é a conta do titular

    [Fact]
    public async Task T27_CofrinhoIndividual_SemContaDeOrigem_SaiDaContaDoTitular()
    {
        await GravarConfiguracao(500m, 500m);

        var ari = await Criar(CofrinhoAriDiaADia, new DepositoRequest(Marco10, 50m, null));
        var asafe = await Criar(CofrinhoAsafeCarro, new DepositoRequest(Marco10, 70m, Pessoa.Asafe));

        Assert.Equal(Pessoa.Ari, ari.ContaOrigem);
        Assert.Equal(Pessoa.Asafe, asafe.ContaOrigem);
        Assert.Equal(450m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(430m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
    }

    /// <summary>D-38 (suposição): uma pessoa não deposita no cofrinho individual da outra.</summary>
    [Fact]
    public async Task T27_CofrinhoIndividualDaOutraPessoa_Devolve400_ENadaEhGravado()
    {
        await GravarConfiguracao(500m, 500m);

        var response = await Post(CofrinhoAriGuardado, new DepositoRequest(Marco10, 50m, Pessoa.Asafe));

        Assert.Equal(["contaOrigem"], (await AssertValidacao(response)).Errors.Keys);
        await AssertNadaGravado();
    }

    // Corpo e valor (B-03, D-29)

    [Fact]
    public async Task T27_ValorComTresCasasDecimais_Devolve400_ENadaEhGravado()
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await Post(CofrinhoAriGuardado, new DepositoRequest(Marco10, 10.005m, Pessoa.Ari));

        Assert.Equal(["O valor deve ter no máximo 2 casas decimais."], (await AssertValidacao(response)).Errors["valor"]);
        await AssertNadaGravado();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task T27_ValorZeroOuNegativo_Devolve400(double valor)
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await Post(CofrinhoAriGuardado, new DepositoRequest(Marco10, (decimal)valor, Pessoa.Ari));

        Assert.Equal(["valor"], (await AssertValidacao(response)).Errors.Keys);
        await AssertNadaGravado();
    }

    [Fact]
    public async Task T27_CorpoSemDataNemValor_ComContaForaDoEnum_Devolve400ComOsTresCampos()
    {
        var response = await Post(CofrinhoCompartilhado1, new DepositoRequest(null, null, (Pessoa)3));

        Assert.Equal(["contaOrigem", "data", "valor"], (await AssertValidacao(response)).Errors.Keys.Order());
        await AssertNadaGravado();
    }

    /// <summary>D-38 (suposição): data anterior ao ano inicial é aceita, como nas entradas e saídas (D-30, D-31).</summary>
    [Fact]
    public async Task T27_DataAnteriorAoAnoInicial_EhAceita()
    {
        await GravarConfiguracao(100m, 0m);

        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(new DateOnly(2026, 12, 1), 40m, null));

        Assert.Equal(new DateOnly(2026, 12, 1), criado.Data);
        Assert.Equal(60m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    // RF-12: editar e excluir (D-39)

    /// <summary>D-39: a versão antiga sai do cálculo, então o próprio depósito não conta duas vezes.</summary>
    [Fact]
    public async Task RF12_DepositoDe100NumaContaDe100_EditadoPara90_EhAceito_SemContarDuasVezes()
    {
        await GravarConfiguracao(100m, 0m);
        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 100m, null));

        var editado = await Editar(criado.Id, new DepositoRequest(Marco10, 90m, null));

        Assert.Equal(new DepositoResponse(criado.Id, Marco10, 90m, CofrinhoAriGuardado, Pessoa.Ari), editado);
        Assert.Equal([editado], await Listar());
        Assert.Equal(10m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(90m, await SaldoDoCofrinho(CofrinhoAriGuardado, FimDeMarco));

        // Voltar ao valor exato do saldo também é aceito (saldo final zero).
        Assert.Equal(100m, (await Editar(criado.Id, new DepositoRequest(Marco10, 100m, null))).Valor);
    }

    [Fact]
    public async Task RF12_EditarParaValorAcimaDoSaldo_Devolve422_ENadaMuda()
    {
        await GravarConfiguracao(100m, 1000m);
        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 60m, null));

        var response = await PutDeposito(criado.Id, new DepositoRequest(new DateOnly(2027, 4, 2), 100.01m, null));

        var problem = await AssertRegra(response);
        Assert.Equal("Lançamento recusado: o saldo da conta de Ari ficaria negativo.", problem.Detail);
        Assert.Equal([criado], await Listar());
        Assert.Equal(40m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    /// <summary>D-39: no Compartilhado a conta de origem pode mudar; o saldo validado é o da conta nova.</summary>
    [Fact]
    public async Task RF12_EditarContaDeOrigemNoCompartilhado_ValidaAContaNova()
    {
        await GravarConfiguracao(100m, 50m);
        var criado = await Criar(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 80m, Pessoa.Ari));

        await AssertRegra(await PutDeposito(criado.Id, new DepositoRequest(Marco10, 80m, Pessoa.Asafe)));
        Assert.Equal([criado], await Listar());

        var editado = await Editar(criado.Id, new DepositoRequest(Marco10, 50m, Pessoa.Asafe));

        Assert.Equal(Pessoa.Asafe, editado.ContaOrigem);
        Assert.Equal(CofrinhoCompartilhado1, editado.CofrinhoId);
        Assert.Equal(100m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(0m, await SaldoDaConta(Pessoa.Asafe, FimDeMarco));
    }

    [Fact]
    public async Task RF12_EditarCompartilhadoSemConta_OuIndividualParaOutraPessoa_OuTresCasas_Devolve400_ENadaMuda()
    {
        await GravarConfiguracao(1000m, 1000m);
        var compartilhado = await Criar(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 10m, Pessoa.Ari));
        var individual = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 20m, null));

        Assert.Equal(["contaOrigem"], (await AssertValidacao(
            await PutDeposito(compartilhado.Id, new DepositoRequest(Marco10, 10m, null)))).Errors.Keys);
        Assert.Equal(["contaOrigem"], (await AssertValidacao(
            await PutDeposito(individual.Id, new DepositoRequest(Marco10, 20m, Pessoa.Asafe)))).Errors.Keys);
        Assert.Equal(["valor"], (await AssertValidacao(
            await PutDeposito(individual.Id, new DepositoRequest(Marco10, 20.005m, null)))).Errors.Keys);
        Assert.Equal(["data", "valor"], (await AssertValidacao(
            await PutDeposito(individual.Id, new DepositoRequest(null, null, null)))).Errors.Keys.Order());

        Assert.Equal([compartilhado, individual], await Listar());
    }

    /// <summary>D-39 (suposição): o cofrinho não é trocado, então desativado não bloqueia a edição (B-04).</summary>
    [Fact]
    public async Task RF12_EditarDepositoDeCofrinhoDesativado_EhAceito()
    {
        await GravarConfiguracao(1000m, 0m);
        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 10m, null));
        Assert.Equal(HttpStatusCode.NoContent,
            (await _client.PostAsync($"/api/cofrinhos/{CofrinhoAriGuardado}/desativar", null)).StatusCode);

        Assert.Equal(15m, (await Editar(criado.Id, new DepositoRequest(Marco10, 15m, null))).Valor);
    }

    /// <summary>D-39: excluir nunca é bloqueado; o cofrinho negativo que resultar é alerta (RF-19).</summary>
    [Fact]
    public async Task RF12_ExcluirNuncaEhBloqueado_MesmoComOCofrinhoFicandoNegativo()
    {
        await GravarConfiguracao(100m, 0m);
        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 100m, null));
        var saida = await _client.PostAsJsonAsync("/api/saidas", new SaidaRequest(
            Marco10, 1, "Viagem", 100m, FormaPagamento.Cofrinho, CofrinhoId: CofrinhoAriGuardado));
        Assert.Equal(HttpStatusCode.Created, saida.StatusCode);

        var response = await _client.DeleteAsync($"{ListUrl}/{criado.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await AssertNadaGravado();
        Assert.Equal(-100m, await SaldoDoCofrinho(CofrinhoAriGuardado, FimDeMarco));
        Assert.Equal(100m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
    }

    [Fact]
    public async Task RF12_EditarOuExcluirIdInexistente_Devolve404()
    {
        await GravarConfiguracao(1000m, 1000m);
        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 10m, null));

        var put = await AssertNaoEncontrado(await PutDeposito(9999, new DepositoRequest(Marco10, 10m, null)));
        var delete = await AssertNaoEncontrado(await _client.DeleteAsync($"{ListUrl}/9999"));

        Assert.Equal(DepositoService.NaoEncontradoMessage, put.Detail);
        Assert.Equal(DepositoService.NaoEncontradoMessage, delete.Detail);
        Assert.Equal([criado], await Listar());
    }

    /// <summary>D-39: o 404 do id vem antes do 400 do corpo.</summary>
    [Fact]
    public async Task RF12_EditarIdInexistente_ComCorpoInvalido_Devolve404()
    {
        await AssertNaoEncontrado(await PutDeposito(9999, new DepositoRequest(null, null, null)));
    }

    /// <summary>RN-03: editar e excluir só movem dinheiro entre a conta e o cofrinho; o patrimônio não muda.</summary>
    [Fact]
    public async Task CA01_EditarEExcluirDeposito_PatrimonioDoCasalContinua1000()
    {
        await GravarConfiguracao(1000m, 0m);
        var criado = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 200m, Pessoa.Ari));

        await Editar(criado.Id, new DepositoRequest(Marco10, 350m, Pessoa.Ari));
        Assert.Equal(650m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(350m, await SaldoDoCofrinho(CofrinhoAriGuardado, FimDeMarco));
        Assert.Equal(1000m, await Patrimonio(FimDeMarco));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{ListUrl}/{criado.Id}")).StatusCode);
        Assert.Equal(1000m, await SaldoDaConta(Pessoa.Ari, FimDeMarco));
        Assert.Equal(0m, await SaldoDoCofrinho(CofrinhoAriGuardado, FimDeMarco));
        Assert.Equal(1000m, await Patrimonio(FimDeMarco));
    }

    // Listagem (D-38)

    [Fact]
    public async Task T27_GetDepositos_FiltraPorAnoMesPessoaECofrinho_OrdenadoPorDataEId()
    {
        await GravarConfiguracao(1000m, 1000m);
        var marcoAri = await Criar(CofrinhoAriGuardado, new DepositoRequest(Marco10, 10m, null));
        var marcoCompartilhadoAsafe = await Criar(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 20m, Pessoa.Asafe));
        var fevereiroAsafe = await Criar(CofrinhoAsafeCarro, new DepositoRequest(new DateOnly(2027, 2, 1), 30m, null));
        var marcoCompartilhadoAri = await Criar(CofrinhoCompartilhado1, new DepositoRequest(Marco10, 40m, Pessoa.Ari));
        var ano2028 = await Criar(CofrinhoAriGuardado, new DepositoRequest(new DateOnly(2028, 1, 5), 50m, null));

        Assert.Equal([fevereiroAsafe, marcoAri, marcoCompartilhadoAsafe, marcoCompartilhadoAri, ano2028], await Listar());
        Assert.Equal([fevereiroAsafe, marcoAri, marcoCompartilhadoAsafe, marcoCompartilhadoAri], await Listar("?ano=2027"));
        Assert.Equal([marcoAri, marcoCompartilhadoAsafe, marcoCompartilhadoAri], await Listar("?ano=2027&mes=3"));
        Assert.Equal([marcoAri, marcoCompartilhadoAri, ano2028], await Listar("?pessoa=1"));
        Assert.Equal([marcoCompartilhadoAsafe, marcoCompartilhadoAri], await Listar($"?cofrinhoId={CofrinhoCompartilhado1}"));
        Assert.Equal([marcoCompartilhadoAri], await Listar($"?ano=2027&mes=3&pessoa=1&cofrinhoId={CofrinhoCompartilhado1}"));
        Assert.Empty(await Listar("?ano=2029"));
        Assert.Empty(await Listar("?cofrinhoId=9999"));
    }

    [Theory]
    [InlineData("?mes=3", "ano")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=0", "ano")]
    [InlineData("?pessoa=3", "pessoa")]
    public async Task T27_GetDepositos_ComFiltroInvalido_Devolve400(string query, string campo)
    {
        var response = await _client.GetAsync($"{ListUrl}{query}");

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    // Auxiliares

    private Task<HttpResponseMessage> Post(int cofrinhoId, DepositoRequest request) =>
        _client.PostAsJsonAsync($"/api/cofrinhos/{cofrinhoId}/depositos", request);

    private async Task<DepositoResponse> Criar(int cofrinhoId, DepositoRequest request)
    {
        var response = await Post(cofrinhoId, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DepositoResponse>())!;
    }

    private Task<HttpResponseMessage> PutDeposito(int id, DepositoRequest request) =>
        _client.PutAsJsonAsync($"{ListUrl}/{id}", request);

    private async Task<DepositoResponse> Editar(int id, DepositoRequest request)
    {
        var response = await PutDeposito(id, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DepositoResponse>())!;
    }

    private async Task<List<DepositoResponse>> Listar(string query = "")
    {
        var response = await _client.GetAsync($"{ListUrl}{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<DepositoResponse>>())!;
    }

    private async Task<decimal> SaldoDoCofrinho(int cofrinhoId, DateOnly data)
    {
        var response = await _client.GetAsync($"/api/cofrinhos/{cofrinhoId}/saldo?data={data:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaldoCofrinhoResponse>())!.Saldo;
    }

    /// <summary>RN-02 e RN-03: saldo da conta calculado com os movimentos gravados (C-09: nada de saldo é gravado).</summary>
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

    /// <summary>Patrimônio do casal: as duas contas mais todos os cofrinhos (RN-03).</summary>
    private async Task<decimal> Patrimonio(DateOnly data)
    {
        var total = await SaldoDaConta(Pessoa.Ari, data) + await SaldoDaConta(Pessoa.Asafe, data);
        foreach (var cofrinhoId in TodosOsCofrinhos)
        {
            total += await SaldoDoCofrinho(cofrinhoId, data);
        }

        return total;
    }

    private async Task AssertNadaGravado()
    {
        Assert.Empty(await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(0, await context.DepositosCofrinho.CountAsync());
    }

    private async Task GravarConfiguracao(decimal saldoAri, decimal saldoAsafe)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.Configuracoes.Add(Configuracao.Criar(2027, saldoAri, saldoAsafe));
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
