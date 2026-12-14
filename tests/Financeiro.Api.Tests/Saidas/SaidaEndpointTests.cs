using System.Net;
using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Saidas;

/// <summary>
/// T-23: saídas únicas contra o banco <c>financeiro_test</c> (RF-06, RN-08, RN-19, RN-20, PA-09, B-03, B-05, D-31, C-14, C-15).
/// Usa as 13 categorias e os 8 cofrinhos da carga inicial. Depósitos, transferências, entradas, cartões e a configuração
/// são gravados direto pelo contexto (os endpoints de depósito e transferência são da T-27 e da T-28).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class SaidaEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string Url = "/api/saidas";
    private const int CategoriaCasa = 1;
    private const int CategoriaVeiculos = 2;
    private const int CofrinhoAriDiaADia = 1;
    private const int CofrinhoCompartilhado1 = 6;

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

    // CA-10 (B-03)

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task CA10_PostSaida_ComValorZeroOuNegativo_Devolve400InformandoOMotivo_ENaoGrava(double valor)
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Ari, (decimal)valor));

        var problem = await AssertValidacao(response);
        Assert.Equal(["valor"], problem.Errors.Keys);
        Assert.Equal(["O valor deve ser maior que zero."], problem.Errors["valor"]);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T23_PostSaida_ComMaisDeDuasCasasDecimais_Devolve400()
    {
        await GravarConfiguracao(1000m, 1000m);

        var response = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Ari, 10.005m));

        Assert.Equal(["O valor deve ter no máximo 2 casas decimais."], (await AssertValidacao(response)).Errors["valor"]);
        Assert.Empty(await Listar());
    }

    // CA-21 (RN-19)

    [Fact]
    public async Task CA21_ContaDoAsafeCom100_SaidaDe150PorPix_Devolve422ComSaldoNegativo_ENadaEhGravado()
    {
        await GravarConfiguracao(0m, 100m);

        var response = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Asafe, 150m));

        var problem = await AssertRegra(response);
        Assert.Equal("Lançamento recusado: o saldo da conta de Asafe ficaria negativo.", problem.Detail);
        Assert.Empty(await Listar());
        await using var context = database.CreateContext(TimeProvider.System);
        Assert.Equal(0, await context.Saidas.CountAsync());
    }

    [Fact]
    public async Task CA21_ContaDoAsafeCom100_SaidaDe100PorPix_DeixaSaldoZero_EhAceita()
    {
        await GravarConfiguracao(0m, 100m);

        var criada = await Criar(Pix(Pessoa.Asafe, 100m));

        Assert.Equal(Pessoa.Asafe, criada.Responsavel);
        Assert.Equal([criada], await Listar());
    }

    /// <summary>D-31: o saldo usa saldo inicial, entradas, saídas, depósitos e transferências gravados até o fim do mês.</summary>
    [Fact]
    public async Task T23_SaldoGuard_ConsideraOsMovimentosGravadosAteOFimDoMesDoLancamento()
    {
        await GravarConfiguracao(0m, 50m);
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.Entradas.Add(Entrada.Criar(new DateOnly(2027, 3, 31), TipoEntrada.Comissao, 200m, Pessoa.Asafe));
            context.Entradas.Add(Entrada.Criar(new DateOnly(2027, 4, 1), TipoEntrada.Comissao, 999m, Pessoa.Asafe)); // mês seguinte
            context.Transferencias.Add(Transferencia.Criar(new DateOnly(2027, 2, 1), 40m, "Ajuda", Pessoa.Asafe, Pessoa.Ari));
            context.Transferencias.Add(Transferencia.Criar(new DateOnly(2027, 2, 2), 10m, "Volta", Pessoa.Ari, Pessoa.Asafe));
            context.DepositosCofrinho.Add(DepositoCofrinho.Criar(new DateOnly(2027, 1, 5), 30m, 4, Pessoa.Asafe));
            await context.SaveChangesAsync();
        }

        // 50 + 200 − 40 + 10 − 30 = 190, já com a saída do dia 1º (que vale pelo mês inteiro).
        await Criar(Pix(Pessoa.Asafe, 90m) with { Data = new DateOnly(2027, 3, 1) });
        var recusada = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Asafe, 100.01m));
        await AssertRegra(recusada);

        await Criar(Pix(Pessoa.Asafe, 100m));
        Assert.Equal(2, (await Listar()).Count);
    }

    [Fact]
    public async Task T23_SaidaDeOutraPessoa_NaoUsaOSaldoDaConta()
    {
        await GravarConfiguracao(500m, 0m);

        await Criar(Pix(Pessoa.Ari, 500m));
        await AssertRegra(await _client.PostAsJsonAsync(Url, Pix(Pessoa.Asafe, 0.01m)));
    }

    /// <summary>D-31: sem configuração informada, os saldos iniciais valem zero.</summary>
    [Fact]
    public async Task T23_SemConfiguracao_PixSemSaldo_Devolve422()
    {
        await AssertRegra(await _client.PostAsJsonAsync(Url, Pix(Pessoa.Ari, 1m)));
        Assert.Empty(await Listar());
    }

    // PA-09: compra no crédito não é bloqueada (CA-23).

    [Fact]
    public async Task CA23_T23_CompraNoCredito_ComSaldoZero_EhAceita()
    {
        await GravarConfiguracao(0m, 0m);
        var cartao = await GravarCartao(Pessoa.Ari, 10, 17);

        var criada = await Criar(Credito(cartao.Id, 80m));

        Assert.Equal(Pessoa.Ari, criada.Responsavel);
        Assert.Equal([criada], await Listar());
    }

    /// <summary>RN-08 e D-09: compra depois do fechamento vai para a fatura do mês seguinte (como o CA-16), e os dois campos são gravados.</summary>
    [Fact]
    public async Task T23_CompraNoCredito_GravaFaturaReferenciaEFaturaVencimento()
    {
        var cartao = await GravarCartao(Pessoa.Ari, 10, 17);

        var criada = await Criar(Credito(cartao.Id, 100m) with { Data = new DateOnly(2027, 3, 11) });

        Assert.Equal(new DateOnly(2027, 4, 1), criada.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 4, 17), criada.FaturaVencimento);
        Assert.Equal(Pessoa.Ari, criada.Pessoa);
        Assert.Equal(cartao.Id, criada.CartaoId);

        await using var context = database.CreateContext(TimeProvider.System);
        var gravada = await context.Saidas.SingleAsync();
        Assert.Equal(new DateOnly(2027, 4, 1), gravada.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 4, 17), gravada.FaturaVencimento);
    }

    [Fact]
    public async Task T23_CompraNoCredito_NoDiaDoFechamento_EntraNaFaturaDoMes()
    {
        var cartao = await GravarCartao(Pessoa.Ari, 10, 17);

        var criada = await Criar(Credito(cartao.Id, 100m));

        Assert.Equal(new DateOnly(2027, 3, 1), criada.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 3, 17), criada.FaturaVencimento);
    }

    /// <summary>D-10: cartão sem dias usa a compatibilidade: vencimento = data da compra.</summary>
    [Fact]
    public async Task T23_CompraNoCredito_CartaoSemDias_UsaACompatibilidade()
    {
        var cartao = await GravarCartao(Pessoa.Asafe, null, null);

        var criada = await Criar(Credito(cartao.Id, 45.5m) with { Data = new DateOnly(2027, 3, 20) });

        Assert.Equal(new DateOnly(2027, 3, 1), criada.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 3, 20), criada.FaturaVencimento);
        Assert.Equal(Pessoa.Asafe, criada.Responsavel);
    }

    [Fact]
    public async Task T23_CompraNoCredito_SemCartao_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(Url, Credito(null, 10m));

        Assert.Equal(["cartaoId"], (await AssertValidacao(response)).Errors.Keys);
    }

    [Fact]
    public async Task T23_CompraNoCredito_ComCartaoInexistente_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(Url, Credito(999, 10m));

        Assert.Equal(["cartaoId"], (await AssertValidacao(response)).Errors.Keys);
    }

    [Fact]
    public async Task T23_CompraNoCredito_ComPessoaDiferenteDaDonaDoCartao_Devolve400()
    {
        var cartao = await GravarCartao(Pessoa.Ari, null, null);

        var response = await _client.PostAsJsonAsync(Url, Credito(cartao.Id, 10m) with { Pessoa = Pessoa.Asafe });

        Assert.Equal(["pessoa"], (await AssertValidacao(response)).Errors.Keys);
        Assert.Empty(await Listar());
    }

    // Saída paga com cofrinho (RN-04, RN-20, RF-13)

    [Fact]
    public async Task T23_SaidaComCofrinhoCompartilhado_SemPessoa_Devolve400_ENaoGrava()
    {
        await GravarDeposito(CofrinhoCompartilhado1, 500m, Pessoa.Ari);

        var response = await _client.PostAsJsonAsync(Url, Cofrinho(CofrinhoCompartilhado1, 50m, null));

        var problem = await AssertValidacao(response);
        Assert.Equal(["pessoaCofrinho"], problem.Errors.Keys);
        Assert.Equal(["Informe qual pessoa está pagando com o cofrinho compartilhado."], problem.Errors["pessoaCofrinho"]);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T23_SaidaComCofrinhoCompartilhado_ComPessoa_EhAceita_ComAPessoaComoResponsavel()
    {
        await GravarDeposito(CofrinhoCompartilhado1, 500m, Pessoa.Ari);

        var criada = await Criar(Cofrinho(CofrinhoCompartilhado1, 50m, Pessoa.Asafe));

        Assert.Equal(FormaPagamento.Cofrinho, criada.Forma);
        Assert.Equal(CofrinhoCompartilhado1, criada.CofrinhoId);
        Assert.Equal(Pessoa.Asafe, criada.PessoaCofrinho);
        Assert.Equal(Pessoa.Asafe, criada.Responsavel);
        Assert.Equal([criada], await Listar("?pessoa=2"));
    }

    /// <summary>RN-04: a saída com cofrinho não depende do saldo da conta, só do saldo do cofrinho.</summary>
    [Fact]
    public async Task T23_SaidaComCofrinho_UsaOSaldoDoCofrinho_E422QuandoFicariaNegativo()
    {
        await GravarConfiguracao(0m, 0m);
        await GravarDeposito(CofrinhoAriDiaADia, 150m, Pessoa.Ari);

        var criada = await Criar(Cofrinho(CofrinhoAriDiaADia, 150m, null));
        Assert.Equal(Pessoa.Ari, criada.Responsavel);

        var problem = await AssertRegra(await _client.PostAsJsonAsync(Url, Cofrinho(CofrinhoAriDiaADia, 0.01m, null)));
        Assert.Equal("Lançamento recusado: o saldo do cofrinho \"Cofrinho Ari - Dia a dia\" ficaria negativo.", problem.Detail);
        Assert.Equal([criada], await Listar());
    }

    [Fact]
    public async Task T23_SaidaComCofrinhoDeTitular_ComPessoaCofrinho_Devolve400()
    {
        await GravarDeposito(CofrinhoAriDiaADia, 150m, Pessoa.Ari);

        var response = await _client.PostAsJsonAsync(Url, Cofrinho(CofrinhoAriDiaADia, 10m, Pessoa.Ari));

        Assert.Equal(["pessoaCofrinho"], (await AssertValidacao(response)).Errors.Keys);
    }

    [Fact]
    public async Task T23_SaidaComCofrinho_SemCofrinhoOuInexistente_Devolve400()
    {
        Assert.Equal(["cofrinhoId"], (await AssertValidacao(await _client.PostAsJsonAsync(Url, Cofrinho(null, 10m, null)))).Errors.Keys);
        Assert.Equal(["cofrinhoId"], (await AssertValidacao(await _client.PostAsJsonAsync(Url, Cofrinho(999, 10m, null)))).Errors.Keys);
    }

    [Fact]
    public async Task T23_SaidaComCofrinhoDesativado_Devolve422()
    {
        await GravarDeposito(CofrinhoAriDiaADia, 150m, Pessoa.Ari);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync($"/api/cofrinhos/{CofrinhoAriDiaADia}/desativar", null)).StatusCode);

        var problem = await AssertRegra(await _client.PostAsJsonAsync(Url, Cofrinho(CofrinhoAriDiaADia, 10m, null)));

        Assert.Equal(SaidaService.CofrinhoDesativadoMessage, problem.Detail);
        Assert.Empty(await Listar());
    }

    // Categoria (RF-06, B-05)

    [Fact]
    public async Task T23_CategoriaDesativada_Devolve422_ENaoGrava()
    {
        await GravarConfiguracao(1000m, 1000m);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsync($"/api/categorias/{CategoriaVeiculos}/desativar", null)).StatusCode);

        var response = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Ari, 10m) with { CategoriaId = CategoriaVeiculos });

        var problem = await AssertRegra(response);
        Assert.Equal(SaidaService.CategoriaDesativadaMessage, problem.Detail);
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T23_CategoriaInexistente_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Ari, 10m) with { CategoriaId = 999 });

        var problem = await AssertValidacao(response);
        Assert.Equal([SaidaService.CategoriaInexistenteMessage], problem.Errors["categoriaId"]);
    }

    [Fact]
    public async Task T23_PostSaida_SemCamposObrigatorios_Devolve400ComOsCincoCampos()
    {
        var response = await _client.PostAsJsonAsync(Url, new { descricao = "   " });

        Assert.Equal(["categoriaId", "data", "descricao", "forma", "valor"], (await AssertValidacao(response)).Errors.Keys.Order());
        Assert.Empty(await Listar());
    }

    [Fact]
    public async Task T23_PostSaida_ComDescricaoDe201Caracteres_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(Url, Pix(Pessoa.Ari, 10m) with { Descricao = new string('a', 201) });

        Assert.Equal(["descricao"], (await AssertValidacao(response)).Errors.Keys);
    }

    [Theory]
    [InlineData(FormaPagamento.Pix, null, null, null, "pessoa")]
    [InlineData(FormaPagamento.Debito, 1, 5, null, "cartaoId")]
    [InlineData(FormaPagamento.Vr, 1, null, 2, "cofrinhoId")]
    [InlineData(FormaPagamento.Vt, 1, null, null, null)]
    [InlineData(FormaPagamento.Dinheiro, 2, null, null, "pessoa")]
    [InlineData(FormaPagamento.ADefinir, 1, null, null, "pessoa")]
    public async Task T23_PostSaida_CampoFaltandoOuQueNaoSeAplicaAForma_Devolve400(
        FormaPagamento forma, int? pessoa, int? cartaoId, int? cofrinhoId, string? campo)
    {
        var request = new SaidaRequest(Marco10, CategoriaCasa, "Teste", 10m, forma, (Pessoa?)pessoa, cartaoId, cofrinhoId);

        var response = await _client.PostAsJsonAsync(Url, request);

        if (campo is null)
        {
            // VT com pessoa é válido; sem saldo, o guard recusa (422), o que mostra que passou pelo 400.
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            return;
        }

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    [Fact]
    public async Task T23_PostSaida_ComFormaInexistente_Devolve400()
    {
        var response = await _client.PostAsJsonAsync(
            Url, new { data = "2027-03-10", categoriaId = CategoriaCasa, descricao = "X", valor = 10m, forma = 99 });

        Assert.Equal(["forma"], (await AssertValidacao(response)).Errors.Keys);
    }

    /// <summary>D-31: "A definir" não tem dono, então não há saldo a proteger, mesmo sem configuração.</summary>
    [Theory]
    [InlineData(FormaPagamento.ADefinir)]
    [InlineData(FormaPagamento.BoletoDebitoAuto)]
    [InlineData(FormaPagamento.Dinheiro)]
    public async Task T23_SaidaSemResponsavel_NaoEhBloqueadaPeloSaldo(FormaPagamento forma)
    {
        var criada = await Criar(new SaidaRequest(Marco10, CategoriaCasa, "Financiamento moto", 588.56m, forma));

        Assert.Null(criada.Pessoa);
        Assert.Null(criada.Responsavel);
        Assert.Equal(SituacaoConta.Pendente, criada.Situacao);
    }

    /// <summary>D-31: a data não é conferida contra o ano inicial, como nas entradas (D-30).</summary>
    [Fact]
    public async Task T23_SaidaComDataAnteriorAoAnoInicial_EhAceita()
    {
        await GravarConfiguracao(100m, 0m);

        var criada = await Criar(Pix(Pessoa.Ari, 30m) with { Data = new DateOnly(2026, 12, 31) });

        Assert.Equal(new DateOnly(2026, 12, 31), criada.Data);
    }

    [Fact]
    public async Task T23_PostSaida_Devolve201ComTodosOsCampos_SemEspacosNaDescricao()
    {
        await GravarConfiguracao(1000m, 0m);

        var response = await _client.PostAsJsonAsync(
            Url, Pix(Pessoa.Ari, 123.45m) with { Descricao = "  Mercado do mês  ", Vencimento = new DateOnly(2027, 3, 15) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var criada = await response.Content.ReadFromJsonAsync<SaidaResponse>();
        Assert.NotNull(criada);
        Assert.True(criada.Id > 0);
        Assert.Equal(
            new SaidaResponse(
                criada.Id, Marco10, CategoriaCasa, "Mercado do mês", 123.45m, FormaPagamento.Pix, Pessoa.Ari,
                null, null, null, new DateOnly(2027, 3, 15), SituacaoConta.Pendente, null, null, null, null, null, Pessoa.Ari),
            criada);
    }

    // GET /saidas

    [Fact]
    public async Task T23_GetSaidas_SemNenhuma_Devolve200ComListaVazia()
    {
        var response = await _client.GetAsync($"{Url}?ano=2027&mes=2&categoriaId=999");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await response.Content.ReadFromJsonAsync<List<SaidaResponse>>())!);
    }

    [Fact]
    public async Task T23_GetSaidas_FiltraPorAnoMesPessoaCategoriaFormaECartao_EOrdenaPorDataEId()
    {
        await GravarConfiguracao(10_000m, 10_000m);
        await GravarDeposito(CofrinhoCompartilhado1, 500m, Pessoa.Ari);
        var cartaoAri = await GravarCartao(Pessoa.Ari, null, null);
        var cartaoAsafe = await GravarCartao(Pessoa.Asafe, null, null);

        var marcoAsafe = await Criar(Pix(Pessoa.Asafe, 10m) with { Data = new DateOnly(2027, 3, 20) });
        var marcoAri = await Criar(Pix(Pessoa.Ari, 11m) with { Data = new DateOnly(2027, 3, 5), CategoriaId = CategoriaVeiculos });
        var creditoAri = await Criar(Credito(cartaoAri.Id, 12m) with { Data = new DateOnly(2027, 3, 5) });
        var creditoAsafe = await Criar(Credito(cartaoAsafe.Id, 13m) with { Data = new DateOnly(2027, 4, 1) });
        var aDefinir = await Criar(new SaidaRequest(new DateOnly(2027, 3, 31), CategoriaCasa, "Boleto", 14m, FormaPagamento.ADefinir));
        var cofrinho = await Criar(Cofrinho(CofrinhoCompartilhado1, 15m, Pessoa.Asafe) with { Data = new DateOnly(2027, 3, 6) });
        var ano2028 = await Criar(Pix(Pessoa.Ari, 16m) with { Data = new DateOnly(2028, 1, 2) });

        Assert.Equal([marcoAri, creditoAri, cofrinho, marcoAsafe, aDefinir, creditoAsafe, ano2028], await Listar());
        Assert.Equal([marcoAri, creditoAri, cofrinho, marcoAsafe, aDefinir], await Listar("?ano=2027&mes=3"));
        Assert.Equal([marcoAri, creditoAri, cofrinho, marcoAsafe, aDefinir, creditoAsafe], await Listar("?ano=2027"));
        Assert.Equal([ano2028], await Listar("?ano=2028"));
        Assert.Equal([marcoAri, creditoAri, ano2028], await Listar("?pessoa=1"));
        Assert.Equal([cofrinho, marcoAsafe, creditoAsafe], await Listar("?pessoa=2"));
        Assert.Equal([marcoAri], await Listar($"?categoriaId={CategoriaVeiculos}"));
        Assert.Equal([creditoAri, creditoAsafe], await Listar($"?forma={(int)FormaPagamento.Credito}"));
        Assert.Equal([creditoAsafe], await Listar($"?cartaoId={cartaoAsafe.Id}"));
        Assert.Equal([creditoAri], await Listar($"?ano=2027&mes=3&pessoa=1&categoriaId={CategoriaCasa}&forma=3&cartaoId={cartaoAri.Id}"));
        Assert.Empty(await Listar("?ano=2029"));
    }

    [Theory]
    [InlineData("?mes=3", "ano")]
    [InlineData("?ano=2027&mes=13", "mes")]
    [InlineData("?ano=0", "ano")]
    [InlineData("?pessoa=3", "pessoa")]
    [InlineData("?forma=99", "forma")]
    public async Task T23_GetSaidas_ComFiltroInvalido_Devolve400(string query, string campo)
    {
        var response = await _client.GetAsync($"{Url}{query}");

        Assert.Equal([campo], (await AssertValidacao(response)).Errors.Keys);
    }

    // Auxiliares

    private static SaidaRequest Pix(Pessoa pessoa, decimal valor) =>
        new(Marco10, CategoriaCasa, "Mercado", valor, FormaPagamento.Pix, pessoa);

    private static SaidaRequest Credito(int? cartaoId, decimal valor) =>
        new(Marco10, CategoriaCasa, "Farmácia", valor, FormaPagamento.Credito, CartaoId: cartaoId);

    private static SaidaRequest Cofrinho(int? cofrinhoId, decimal valor, Pessoa? pessoaCofrinho) =>
        new(Marco10, CategoriaCasa, "Passagem", valor, FormaPagamento.Cofrinho, CofrinhoId: cofrinhoId, PessoaCofrinho: pessoaCofrinho);

    private async Task<SaidaResponse> Criar(SaidaRequest request)
    {
        var response = await _client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaidaResponse>())!;
    }

    private async Task<List<SaidaResponse>> Listar(string query = "")
    {
        var response = await _client.GetAsync($"{Url}{query}");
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

    private async Task GravarDeposito(int cofrinhoId, decimal valor, Pessoa contaOrigem)
    {
        await using var context = database.CreateContext(TimeProvider.System);
        context.DepositosCofrinho.Add(DepositoCofrinho.Criar(new DateOnly(2027, 1, 5), valor, cofrinhoId, contaOrigem));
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
}
