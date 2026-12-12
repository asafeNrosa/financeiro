using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Importacoes;
using Financeiro.Application.Paineis;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Tests.Fakes;
using Financeiro.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Importacoes;

/// <summary>
/// T-37: <c>POST /importacao</c> contra o banco <c>financeiro_test</c> (RF-21, B-09, D-49 a D-51), com uma planilha
/// fictícia montada em memória (C-23).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class ImportacaoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string DiaADia = "Cofrinho Ari - Dia a dia";
    private const string Carro = "Cofrinho Asafe - Carro";
    private const string Abastecer = "Cofrinho Asafe - Abastecer";
    private const string Compartilhado = "Compartilhado 1";

    private readonly FakeClock _clock = new(new DateOnly(2026, 12, 12));
    private readonly PlanilhaFicticia _planilha = new();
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
        _planilha.Dispose();
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task RF21_PlanilhaCompleta_ImportaTudoERelataPorAba()
    {
        _planilha
            .SaldosDasContas(1000.50, 2000)
            .Cofrinho(5, DiaADia, "Ari", 100, 500, "Gastos do dia")
            .Cofrinho(6, Abastecer, "Asafe", 50)
            .Entrada(4, "ARI", "Salário", (1, 3000, "PIX Ari"), (2, 3000, "PIX Ari"))
            .Saida(4, "CASA", "Aluguel", (1, 1200, "PIX Asafe"), (2, 1200, "PIX Asafe"))
            .Saida(5, "CASA", "Sem preço", (1, "abc", "PIX Ari"))
            .Movimento(70, "Aporte (Guardar)", (1, 200, DiaADia));

        var relatorio = await Importar();

        Assert.Equal((2027, 9, 1), (relatorio.Ano, relatorio.TotalImportadas, relatorio.TotalIgnoradas));
        Assert.Equal(["DASHBOARD", "COFRINHOS", "ENTRADAS", "SAÍDAS"], relatorio.Abas.Select(a => a.Aba));
        Assert.Equal([2, 2, 2, 3], relatorio.Abas.Select(a => a.Importadas.Count));
        Assert.Equal(new LinhaImportadaResponse(4, "F4", 2, "Salário", 3000m), Aba(relatorio, "ENTRADAS").Importadas[1]);
        Assert.Contains(relatorio.Avisos, a => a.Contains("transferências"));

        // Ari: 1.000,50 + 3.000 − 200; Asafe: 2.000 − 1.200. Cofrinhos: 100 + 200 e 50.
        Assert.Equal((3800.50m, 300m), await SaldosEm(1, Pessoa.Ari));
        Assert.Equal((800m, 50m), await SaldosEm(1, Pessoa.Asafe));
    }

    [Fact]
    public async Task RF21_SaldosIniciais_GravamAConfiguracaoComOAnoInformado()
    {
        _planilha.SaldosDasContas(1234.56, 0.1);

        await Importar();

        Assert.Equal(
            new ConfiguracaoResponse(2027, 1234.56m, 0.10m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
    }

    [Fact]
    public async Task RF21_SaldosIniciais_VaziosNaoApagamOsGravados_EATrocaEhAvisada()
    {
        await Configurar(2027, 500m, 700m);
        _planilha.SaldosDasContas(Blank.Value, 900);

        var relatorio = await Importar();

        Assert.Equal(
            new ConfiguracaoResponse(2027, 500m, 900m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
        Assert.Contains("R$ 700,00 para R$ 900,00", Assert.Single(Aba(relatorio, "DASHBOARD").Avisos));
    }

    /// <summary>RN-21: o ano inicial não muda; os lançamentos entram mesmo assim.</summary>
    [Fact]
    public async Task B09_SaldosIniciaisDeOutroAno_SaoIgnoradosComMotivo_EOsLancamentosEntram()
    {
        await Configurar(2026, 500m, 700m);
        _planilha
            .SaldosDasContas(1000, 2000)
            .Cofrinho(5, DiaADia, "Ari", 100)
            .Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));

        var relatorio = await Importar();

        var dashboard = Aba(relatorio, "DASHBOARD");
        Assert.Empty(dashboard.Importadas);
        Assert.Equal(["C5", "C6"], dashboard.Ignoradas.Select(i => i.Celula));
        Assert.All(dashboard.Ignoradas, i => Assert.Contains("ano inicial (2026)", i.Motivo));
        Assert.Equal(
            new ConfiguracaoResponse(2026, 500m, 700m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
        Assert.Equal(0m, (await Cofrinho(DiaADia)).SaldoInicial);
        Assert.Contains(Aba(relatorio, "COFRINHOS").Avisos, a => a.Contains("não aplicado"));
        Assert.Single(await Saidas());
    }

    [Fact]
    public async Task B09_SaldoInicialInvalido_IgnoraSoAquelaConta()
    {
        _planilha.SaldosDasContas("mil reais", 2000);

        var relatorio = await Importar();

        var ignorada = Assert.Single(Aba(relatorio, "DASHBOARD").Ignoradas);
        Assert.Equal(("C5", "mil reais"), (ignorada.Celula, ignorada.Valor));
        Assert.Contains("Valor inválido", ignorada.Motivo);
        Assert.Equal(
            new ConfiguracaoResponse(2027, 0m, 2000m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
    }

    [Fact]
    public async Task RF21_Cofrinhos_CriaOsQueFaltam_CompletaOsQueExistem_ENaoMexeNosOutros()
    {
        var antes = await Cofrinhos();
        _planilha
            .Cofrinho(5, DiaADia, "Ari", 150.25, 1000, "Gastos do dia")
            .Cofrinho(6, Abastecer, "Asafe", 80, 400, "Combustível")
            .Cofrinho(7, "Novo Cofrinho 1", "Compartilhado", Blank.Value);

        var relatorio = Aba(await Importar(), "COFRINHOS");

        Assert.Equal(3, relatorio.Importadas.Count);
        Assert.Empty(relatorio.Ignoradas);
        var existente = await Cofrinho(DiaADia);
        Assert.Equal((150.25m, 1000m, "Gastos do dia"), (existente.SaldoInicial, existente.Meta, existente.Objetivo));
        var criado = await Cofrinho(Abastecer);
        Assert.Equal(
            (TitularCofrinho.Asafe, 80m, 400m, "Combustível", true),
            (criado.Titular, criado.SaldoInicial, criado.Meta, criado.Objetivo, criado.Ativo));
        Assert.Equal(TitularCofrinho.Compartilhado, (await Cofrinho("Novo Cofrinho 1")).Titular);
        Assert.Equal(2, relatorio.Avisos.Count(a => a.StartsWith("Cofrinho criado")));

        var depois = await Cofrinhos();
        Assert.Equal(antes.Count + 2, depois.Count);
        Assert.All(antes.Where(c => c.Nome != DiaADia), c => Assert.Contains(c, depois));
    }

    /// <summary>D-51: objetivo, meta e titular que o usuário já cadastrou não são trocados.</summary>
    [Fact]
    public async Task RF21_CofrinhoExistente_MantemMetaObjetivoETitularDoSistema()
    {
        var id = (await Cofrinho(DiaADia)).Id;
        (await _client.PutAsJsonAsync(
            $"/api/cofrinhos/{id}", new EditarCofrinhoRequest(DiaADia, TitularCofrinho.Ari, "Meu objetivo", 300m)))
            .EnsureSuccessStatusCode();
        _planilha.Cofrinho(5, DiaADia, "Asafe", 10, 1000, "Outro");

        var relatorio = Aba(await Importar(), "COFRINHOS");

        var cofrinho = await Cofrinho(DiaADia);
        Assert.Equal(
            (TitularCofrinho.Ari, "Meu objetivo", 300m, 10m),
            (cofrinho.Titular, cofrinho.Objetivo, cofrinho.Meta, cofrinho.SaldoInicial));
        Assert.Contains("vale o do sistema", Assert.Single(relatorio.Avisos));
    }

    [Fact]
    public async Task B09_CofrinhosProblematicos_SaoIgnoradosComMotivo_EOsOutrosEntram()
    {
        _planilha
            .Cofrinho(5, "Sem titular", "Fulano", 10)
            .Cofrinho(6, "Negativo", "Ari", -10)
            .Cofrinho(7, "Meta errada", "Ari", 10, "muito")
            .Cofrinho(8, Abastecer, "Asafe", 10)
            .Cofrinho(9, Abastecer.ToUpperInvariant(), "Asafe", 99);

        var relatorio = Aba(await Importar(), "COFRINHOS");

        Assert.Equal([5, 6, 7, 9], relatorio.Ignoradas.Select(i => i.Linha));
        Assert.Contains("Titular desconhecido", relatorio.Ignoradas[0].Motivo);
        Assert.Contains("Valor inválido", relatorio.Ignoradas[1].Motivo);
        Assert.Contains("Valor inválido na meta", relatorio.Ignoradas[2].Motivo);
        Assert.Contains("repetido", relatorio.Ignoradas[3].Motivo);
        Assert.Equal(10m, (await Cofrinho(Abastecer)).SaldoInicial);
    }

    [Fact]
    public async Task RF21_Entradas_DefinemPessoaTipoEData()
    {
        _planilha
            .Entrada(4, "ARI", "Salário", (3, 3000, "PIX Ari"))
            .Entrada(5, "ASAFE", "Comissões", (3, 400, null))
            .Entrada(6, "ASAFE", "Benefício", (3, 500, "VR Asafe"))
            .Entrada(7, "ARI", "1ª parcela do 13º salário", (11, 1500, "PIX Ari"))
            .Entrada(8, "ARI", "2ª parcela do 13º", (12, 1400.75, "PIX Ari"))
            .Entrada(9, "ASAFE", "Vale transporte", (3, 90, "PIX Asafe"))
            .Entrada(10, "ASAFE", "Vale", (3, 60, "Dinheiro"))
            .Entrada(11, "OUTROS", "Venda do sofá", (3, 250, "PIX Ari"));

        var relatorio = Aba(await Importar(), "ENTRADAS");

        Assert.Equal((8, 0), (relatorio.Importadas.Count, relatorio.Ignoradas.Count));
        var entradas = await Ler(c => c.Entradas);
        Assert.Equal(
            [
                (new DateOnly(2027, 3, 1), TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari, "Salário"),
                (new DateOnly(2027, 3, 1), TipoEntrada.Comissao, 400m, Pessoa.Asafe, "Comissões"),
                (new DateOnly(2027, 3, 1), TipoEntrada.Vr, 500m, Pessoa.Asafe, "Benefício"),
                (new DateOnly(2027, 11, 1), TipoEntrada.PrimeiraParcela13, 1500m, Pessoa.Ari, "1ª parcela do 13º salário"),
                (new DateOnly(2027, 12, 1), TipoEntrada.SegundaParcela13, 1400.75m, Pessoa.Ari, "2ª parcela do 13º"),
                (new DateOnly(2027, 3, 1), TipoEntrada.Vt, 90m, Pessoa.Asafe, "Vale transporte"),
                (new DateOnly(2027, 3, 1), TipoEntrada.Vale, 60m, Pessoa.Asafe, "Vale"),
                (new DateOnly(2027, 3, 1), TipoEntrada.Outros, 250m, Pessoa.Ari, "Venda do sofá"),
            ],
            entradas.OrderBy(e => e.Id).Select(e => (e.Data, e.Tipo, e.Valor, e.Pessoa, e.Descricao!)));
    }

    [Fact]
    public async Task B09_EntradasProblematicas_SaoIgnoradasComMotivo_EAsOutrasEntram()
    {
        _planilha
            .Entrada(4, "OUTROS", "Presente", (1, 100, null), (2, 110, "Dinheiro"), (3, 120, "PIX Asafe"))
            .Entrada(5, "ARI", "Conta trocada", (1, 100, "PIX Asafe"))
            .Entrada(6, "FULANO", "Ninguém", (1, 100, "PIX Ari"))
            .Entrada(7, "ARI", "Forma nova", (1, 100, "Cheque"))
            .Entrada(8, "ARI", null, (1, 100, "PIX Ari"))
            .Entrada(9, "OUTROS", "Vaquinha", (1, 100, Compartilhado));

        var relatorio = Aba(await Importar(), "ENTRADAS");

        Assert.Equal(("H4", 120m), (Assert.Single(relatorio.Importadas).Celula, relatorio.Importadas[0].Valor));
        Assert.Equal(["D4", "F4", "D5", "D6", "D7", "D8", "D9"], relatorio.Ignoradas.Select(i => i.Celula));
        Assert.Equal(ImportacaoService.OutrosSemPessoaMotivo, relatorio.Ignoradas[0].Motivo);
        Assert.Equal(ImportacaoService.OutrosSemPessoaMotivo, relatorio.Ignoradas[1].Motivo);
        Assert.Contains("divergentes", relatorio.Ignoradas[2].Motivo);
        Assert.Contains("Pessoa desconhecida", relatorio.Ignoradas[3].Motivo);
        Assert.Contains("Forma desconhecida: \"Cheque\"", relatorio.Ignoradas[4].Motivo);
        Assert.Equal(ImportacaoService.DescricaoVaziaMotivo, relatorio.Ignoradas[5].Motivo);
        Assert.Equal(ImportacaoService.CompartilhadoSemPessoaMotivo, relatorio.Ignoradas[6].Motivo);
        Assert.Single(await Ler(c => c.Entradas));
    }

    /// <summary>D-51: entra na conta do titular e vai para o cofrinho; a conta não muda e o cofrinho aumenta.</summary>
    [Fact]
    public async Task RF21_EntradaNumCofrinho_ViraEntradaEDepositoDoTitular()
    {
        _planilha
            .SaldosDasContas(1000, 1000)
            .Entrada(4, "OUTROS", "Rendimento", (1, 70, DiaADia))
            .Entrada(5, "ASAFE", "Bônus", (1, 30, Compartilhado))
            .Entrada(6, "ASAFE", "Cofrinho da Ari", (1, 40, DiaADia));

        var relatorio = Aba(await Importar(), "ENTRADAS");

        Assert.Equal((2, 1), (relatorio.Importadas.Count, relatorio.Ignoradas.Count));
        Assert.Contains("é de Ari", relatorio.Ignoradas[0].Motivo);
        Assert.Equal(2, relatorio.Avisos.Count);
        Assert.Equal((1000m, 70m), await SaldosEm(1, Pessoa.Ari));
        Assert.Equal(1000m, (await SaldosEm(1, Pessoa.Asafe)).Disponivel);
        var depositos = await Ler(c => c.DepositosCofrinho);
        Assert.Equal([(70m, Pessoa.Ari), (30m, Pessoa.Asafe)], depositos.OrderBy(d => d.Id).Select(d => (d.Valor, d.ContaOrigem)));
        var entradas = await Ler(c => c.Entradas);
        Assert.Equal(entradas.Select(e => e.OrigemImportacao).Order(), depositos.Select(d => d.OrigemImportacao).Order());
    }

    [Fact]
    public async Task RF21_Saidas_CadaFormaViraAFormaDoSistema()
    {
        _planilha
            .Saida(4, "CASA", "Pix", (1, 10, "PIX Ari"))
            .Saida(5, "CASA", "Débito", (1, 11, "Débito Asafe"))
            .Saida(6, "CASA", "Refeição", (1, 12, "VR Asafe"))
            .Saida(7, "CASA", "Ônibus", (1, 13, "VT Ari"))
            .Saida(8, "CASA", "Feira", (1, 14, "Dinheiro"))
            .Saida(9, "CASA", "Luz", (1, 15, "Boleto / Débito Auto"))
            .Saida(10, "VEÍCULOS", "Oficina", (1, 16, Carro));

        var relatorio = Aba(await Importar(), "SAÍDAS");

        Assert.Empty(relatorio.Ignoradas);
        var carro = (await Cofrinho(Carro)).Id;
        Assert.Equal(
            [
                ("Pix", FormaPagamento.Pix, Pessoa.Ari, Pessoa.Ari, null),
                ("Débito", FormaPagamento.Debito, Pessoa.Asafe, Pessoa.Asafe, null),
                ("Refeição", FormaPagamento.Vr, Pessoa.Asafe, Pessoa.Asafe, null),
                ("Ônibus", FormaPagamento.Vt, Pessoa.Ari, Pessoa.Ari, null),
                ("Feira", FormaPagamento.Dinheiro, null, null, null),
                ("Luz", FormaPagamento.BoletoDebitoAuto, null, null, null),
                ("Oficina", FormaPagamento.Cofrinho, null, (Pessoa?)Pessoa.Asafe, (int?)carro),
            ],
            (await Saidas()).Select(s => (s.Descricao, s.Forma, s.Pessoa, s.Responsavel, s.CofrinhoId)));
    }

    /// <summary>B-12: forma vazia fica "A definir", pendente, e não pode ser marcada como paga.</summary>
    [Fact]
    public async Task RF21_SaidaSemForma_FicaADefinirENuncaPaga()
    {
        _planilha.Saida(4, "CASA", "Sem forma", (5, 80, null));

        await Importar();

        var saida = Assert.Single(await Saidas());
        Assert.Equal(
            (FormaPagamento.ADefinir, SituacaoConta.Pendente, null, null),
            (saida.Forma, saida.Situacao, saida.Responsavel, saida.DataPagamento));
        var pagar = await _client.PostAsJsonAsync(
            $"/api/saidas/{saida.Id}/pagar", new { dataPagamento = new DateOnly(2027, 5, 10) });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pagar.StatusCode);
    }

    /// <summary>D-10 e C-17: cartão genérico sem dias; a fatura vence na data da compra.</summary>
    [Fact]
    public async Task RF21_Credito_CriaOCartaoGenericoSemDias_EUsaACompatibilidade()
    {
        _planilha
            .SaldosDasContas(1000, 1000)
            .Saida(4, "LAZER", "Cinema", (4, 60, "Crédito Ari"), (5, 40, "Crédito Ari"));

        var relatorio = Aba(await Importar(), "SAÍDAS");

        var cartao = Assert.Single((await _client.GetFromJsonAsync<List<CartaoResponse>>("/api/cartoes"))!);
        Assert.Equal(("Crédito Ari", Pessoa.Ari, null, null), (cartao.Nome, cartao.Pessoa, cartao.DiaFechamento, cartao.DiaVencimento));
        Assert.Contains("Cartão criado: \"Crédito Ari\"", Assert.Single(relatorio.Avisos));
        Assert.All(await Saidas(), s => Assert.Equal(
            (FormaPagamento.Credito, cartao.Id, Pessoa.Ari, s.Data, s.Data),
            (s.Forma, s.CartaoId!.Value, s.Pessoa, s.FaturaReferencia, s.FaturaVencimento)));
        Assert.Equal(940m, (await SaldosEm(4, Pessoa.Ari)).Disponivel);
        Assert.Equal(900m, (await SaldosEm(5, Pessoa.Ari)).Disponivel);
    }

    [Fact]
    public async Task RF21_CartaoGenericoJaCadastrado_EhReaproveitado()
    {
        var cartao = await (await _client.PostAsJsonAsync("/api/cartoes", new CriarCartaoRequest("Crédito Ari", Pessoa.Ari, 20, 5)))
            .Content.ReadFromJsonAsync<CartaoResponse>();
        _planilha.Saida(4, "LAZER", "Cinema", (4, 60, "Crédito Ari"));

        var relatorio = Aba(await Importar(), "SAÍDAS");

        Assert.Single((await _client.GetFromJsonAsync<List<CartaoResponse>>("/api/cartoes"))!);
        var saida = Assert.Single(await Saidas());
        Assert.Equal((cartao!.Id, new DateOnly(2027, 5, 5)), (saida.CartaoId!.Value, saida.FaturaVencimento));
        Assert.Contains("tem dias cadastrados", Assert.Single(relatorio.Avisos));
    }

    /// <summary>RF-01 e D-52: o alias leva a uma categoria da carga, com um aviso por linha; nenhuma é criada.</summary>
    [Fact]
    public async Task RF21_Categorias_AliasEBlocosDeCartao_SemCriarCategoria()
    {
        var categoriasAntes = (await Ler(c => c.Categorias)).Select(c => (c.Id, c.Nome)).Order().ToList();
        _planilha
            .Saida(4, "PREVIDÊNCIA", "Seguro de vida", (1, 10, "PIX Ari"))
            .Saida(5, "ABASTECIMENTOS", "Gasolina", (1, 20, "PIX Asafe"), (2, 20, "PIX Asafe"))
            .Saida(6, "MERCADO", "Compra do mês", (1, 30, "VR Ari"))
            .Saida(7, "CARTÃO ARI", "Loja", (1, 40, "Crédito Ari"), (2, 40, "Crédito Ari"))
            .Saida(8, "CARTÃO ASAFE", "Livro", (1, 50, "Crédito Asafe"));

        var relatorio = Aba(await Importar(), "SAÍDAS");

        Assert.Empty(relatorio.Ignoradas);
        var nomes = (await Ler(c => c.Categorias)).ToDictionary(c => c.Id, c => c.Nome);
        Assert.Equal(13, nomes.Count);
        Assert.Equal(categoriasAntes, nomes.Select(n => (n.Key, n.Value)).Order());
        Assert.Equal(
            [
                ("Seguro de vida", "Previdência & Seguros"),
                ("Gasolina", "Veículos"),
                ("Compra do mês", "Alimentação"),
                ("Loja", "Extras"),
                ("Livro", "Extras"),
            ],
            (await Saidas()).Where(s => s.Data.Month == 1).Select(s => (s.Descricao, nomes[s.CategoriaId])));
        Assert.Equal(
            [
                "Linha 4: categoria \"PREVIDÊNCIA\" importada como \"Previdência & Seguros\".",
                "Linha 5: categoria \"ABASTECIMENTOS\" importada como \"Veículos\".",
                "Linha 6: categoria \"MERCADO\" importada como \"Alimentação\".",
            ],
            relatorio.Avisos.Where(a => a.StartsWith("Linha ")));
        Assert.DoesNotContain(relatorio.Avisos, a => a.Contains("Categoria criada"));
        Assert.Contains("2 lançamento(s) do bloco CARTÃO ARI foram para a categoria Extras.", relatorio.Avisos);
        Assert.Contains("1 lançamento(s) do bloco CARTÃO ASAFE foram para a categoria Extras.", relatorio.Avisos);
    }

    [Fact]
    public async Task RF21_ValorRepetidoEmVariosMeses_ViraLancamentosIndividuais()
    {
        _planilha.Saida(4, "CASA", "Internet", [.. Enumerable.Range(1, 12).Select(m => (m, (XLCellValue)99.9, (string?)"PIX Ari"))]);

        await Importar();

        var saidas = await Saidas();
        Assert.Equal(Enumerable.Range(1, 12).Select(m => new DateOnly(2027, m, 1)), saidas.Select(s => s.Data));
        Assert.All(saidas, s => Assert.Equal((99.90m, null), (s.Valor, s.SerieId)));
        Assert.Empty(await Ler(c => c.SeriesSaida));
    }

    [Fact]
    public async Task B09_SaidasProblematicas_SaoIgnoradasComMotivo_EAsOutrasEntram()
    {
        _planilha
            .Saida(4, "CASA", "Antes", (1, 10, "PIX Ari"))
            .Saida(5, "VIAGENS", "Categoria nova", (1, 10, "PIX Ari"))
            .Saida(6, "CASA", "Forma nova", (1, 10, "Cheque"))
            .Saida(7, "CASA", "Cofrinho novo", (1, 10, "Cofrinho Inventado"))
            .Saida(8, "CASA", "Do casal", (1, 10, Compartilhado))
            .Saida(9, "CASA", "Texto", (1, "abc", "PIX Ari"))
            .Saida(10, "CASA", "Negativo", (1, -5, "PIX Ari"))
            .Saida(11, "CASA", "Três casas", (1, 1.005, "PIX Ari"))
            .Saida(12, "CASA", null, (1, 10, "PIX Ari"))
            .Saida(13, "CASA", new string('x', 201), (1, 10, "PIX Ari"))
            .Saida(14, "CASA", "Enorme", (1, 1e17, "PIX Ari"))
            .Saida(15, "MERCADO", "Inválida", (1, "dez", "PIX Ari"))
            .Saida(16, "CASA", "Depois", (1, 20, "PIX Ari"));
        _planilha.Saida(17, "CASA", "Fórmula");
        _planilha.Saidas.Cell("D17").FormulaA1 = "10+20";

        var relatorio = Aba(await Importar(), "SAÍDAS");

        Assert.Equal(["Antes", "Depois"], (await Saidas()).Select(s => s.Descricao));
        Assert.Equal([4, 16], relatorio.Importadas.Select(i => i.Linha));
        Assert.Equal([5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 17], relatorio.Ignoradas.Select(i => i.Linha));
        string Motivo(int linha) => relatorio.Ignoradas.Single(i => i.Linha == linha).Motivo;
        Assert.Equal("Categoria desconhecida: \"VIAGENS\".", Motivo(5));
        Assert.Equal("Forma desconhecida: \"Cheque\".", Motivo(6));
        Assert.Equal("Cofrinho inexistente: \"Cofrinho Inventado\".", Motivo(7));
        Assert.Equal(ImportacaoService.CompartilhadoSemPessoaMotivo, Motivo(8));
        Assert.Equal(ImportacaoService.DescricaoVaziaMotivo, Motivo(12));
        Assert.Contains("200 caracteres", Motivo(13));
        Assert.Equal(ImportacaoService.CelulaComFormulaMotivo, Motivo(17));
        Assert.All(new[] { 9, 10, 11, 14, 15 }, linha => Assert.StartsWith("Valor inválido: ", Motivo(linha)));

        // D-52: nenhuma categoria é criada, e a linha inválida de MERCADO não gera o aviso do alias.
        Assert.Empty(relatorio.Avisos);
        Assert.Equal(13, (await Ler(c => c.Categorias)).Count);
    }

    [Fact]
    public async Task B09_CadastroDesativado_IgnoraALinhaComMotivo()
    {
        (await _client.PostAsync("/api/categorias/1/desativar", null)).EnsureSuccessStatusCode();
        (await _client.PostAsync($"/api/cofrinhos/{(await Cofrinho(Carro)).Id}/desativar", null)).EnsureSuccessStatusCode();
        _planilha
            .Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"))
            .Saida(5, "LAZER", "Passeio", (1, 10, Carro))
            .Saida(6, "LAZER", "Cinema", (1, 10, "PIX Ari"));

        var relatorio = Aba(await Importar(), "SAÍDAS");

        Assert.Equal(
            [SaidaService.CategoriaDesativadaMessage, SaidaService.CofrinhoDesativadoMessage],
            relatorio.Ignoradas.Select(i => i.Motivo));
        Assert.Equal("Cinema", Assert.Single(await Saidas()).Descricao);
    }

    /// <summary>D-50: totais, colunas de fórmula e células vazias ou com zero ficam fora até do relatório.</summary>
    [Fact]
    public async Task RF21_TotaisZerosEVazias_NaoEntramNemNoRelatorio()
    {
        _planilha
            .Saida(4, "CASA", "Só em março", (1, 0, "PIX Ari"), (2, Blank.Value, "PIX Ari"), (3, 10, "PIX Ari"))
            .Entrada(4, "ARI", "Nunca veio", (1, 0, "PIX Ari"));

        var relatorio = await Importar();

        Assert.Equal((1, 0), (relatorio.TotalImportadas, relatorio.TotalIgnoradas));
        Assert.Equal(new DateOnly(2027, 3, 1), Assert.Single(await Saidas()).Data);
        Assert.DoesNotContain(await Cofrinhos(), c => c.Nome == "Abaixo do total");
    }

    [Fact]
    public async Task RF21_BlocoEmCelulaMesclada_ValeParaTodasAsLinhasDaMescla()
    {
        _planilha
            .Saida(4, "IGREJA", "Dízimo", (1, 10, "PIX Ari"))
            .Saida(5, null, "Oferta", (1, 20, "PIX Ari"));
        _planilha.Saidas.Range("B4:B5").Merge();

        Assert.Equal(0, (await Importar()).TotalIgnoradas);

        Assert.Single((await Saidas()).Select(s => s.CategoriaId).Distinct());
    }

    [Fact]
    public async Task RF21_Aportes_ViramDepositosDaContaDoTitular_EOsDemaisSaoIgnorados()
    {
        _planilha
            .SaldosDasContas(1000, 1000)
            .Cofrinho(5, Abastecer, "Asafe", 5)
            .Movimento(70, "Aporte (Guardar)", (1, 100, DiaADia), (12, 200, Abastecer))
            .Movimento(71, "Aporte (Guardar)", (1, 30, Compartilhado), (2, 30, "Cofrinho Inventado"), (3, 30, null))
            .Movimento(79, "Resgate (Usar)", (1, 40, DiaADia))
            .Movimento(80, "Aporte (Guardar)", (1, 999, DiaADia));

        var relatorio = Aba(await Importar(), "SAÍDAS");

        Assert.Equal(["D70", "Z70"], relatorio.Importadas.Select(i => i.Celula));
        Assert.Equal(["D71", "F71", "H71", "D79"], relatorio.Ignoradas.Select(i => i.Celula));
        Assert.Equal(ImportacaoService.CompartilhadoSemPessoaMotivo, relatorio.Ignoradas[0].Motivo);
        Assert.Equal("Cofrinho inexistente: \"Cofrinho Inventado\".", relatorio.Ignoradas[1].Motivo);
        Assert.Equal("Cofrinho não informado.", relatorio.Ignoradas[2].Motivo);
        Assert.Equal(ImportacaoService.ResgateMotivo, relatorio.Ignoradas[3].Motivo);

        Assert.Equal(
            [(new DateOnly(2027, 1, 1), 100m, Pessoa.Ari), (new DateOnly(2027, 12, 1), 200m, Pessoa.Asafe)],
            (await Ler(c => c.DepositosCofrinho)).OrderBy(d => d.Id).Select(d => (d.Data, d.Valor, d.ContaOrigem)));
        Assert.Equal((900m, 100m), await SaldosEm(12, Pessoa.Ari));
        Assert.Equal((800m, 205m), await SaldosEm(12, Pessoa.Asafe));
    }

    /// <summary>D-51: o SaldoGuard não é chamado; o saldo fica negativo e a saída entra.</summary>
    [Fact]
    public async Task RF21_SaldoNegativo_NaoBloqueiaAImportacao()
    {
        _planilha
            .Saida(4, "CASA", "Aluguel", (1, 1200, "PIX Ari"))
            .Saida(5, "CASA", "Conserto", (1, 50, Carro))
            .Movimento(70, "Aporte (Guardar)", (1, 100, DiaADia));

        Assert.Equal((3, 0), await Totais());

        Assert.Equal(-1300m, (await SaldosEm(1, Pessoa.Ari)).Disponivel);
    }

    [Fact]
    public async Task RF21_OrigemImportacao_GravadaEmTodosOsLancamentos_EEstavelEntreImportacoes()
    {
        _planilha
            .Entrada(4, "ARI", "Salário", (1, 3000, "PIX Ari"))
            .Saida(4, "CASA", "Café", (1, 10, "PIX Ari"), (2, 10, "PIX Ari"))
            .Saida(5, "CASA", "Café", (1, 10, "PIX Ari"))
            .Saida(6, "CASA", "Cafe", (1, 10, "PIX Ari"))
            .Movimento(70, "Aporte (Guardar)", (1, 100, DiaADia));

        await Importar();
        var primeira = await Origens();

        Assert.Equal(6, primeira.Count);
        Assert.Equal(6, primeira.Distinct().Count());
        Assert.All(primeira, o => Assert.StartsWith("planilha:2027-", o));

        // As mesmas linhas, com outra no meio: as chaves das linhas que já existiam não mudam.
        await database.ResetAsync();
        _planilha.Saida(5, "CASA", "Linha nova", (1, 99, "PIX Ari")).Saida(40, "CASA", "Café", (1, 10, "PIX Ari"));
        await Importar();

        var segunda = await Origens();
        Assert.Equal(7, segunda.Count);
        Assert.Empty(primeira.Except(segunda));
    }

    /// <summary>T-38 e D-53: importar de novo grava só o que é novo; o saldo inicial trocado segue o D-51.</summary>
    [Fact]
    public async Task RF21_ImportarDeNovo_GravaSoOQueEhNovo_EAvisaATrocaDeSaldo()
    {
        _planilha.SaldosDasContas(1000, 1000).Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));
        await Importar();
        var aluguel = Assert.Single(await Saidas());
        _planilha.SaldosDasContas(5000, 5000).Cofrinho(5, Abastecer, "Asafe", 1).Entrada(4, "ARI", "Salário", (1, 5, null));

        var relatorio = await Importar();

        Assert.Equal((5, 4, 1), (relatorio.TotalLidas, relatorio.TotalImportadas, relatorio.TotalJaImportadas));
        Assert.Equal(aluguel, Assert.Single(await Saidas()));
        Assert.Equal(5m, Assert.Single(await Ler(c => c.Entradas)).Valor);
        Assert.Equal(1m, (await Cofrinho(Abastecer)).SaldoInicial);
        Assert.Equal(
            new ConfiguracaoResponse(2027, 5000m, 5000m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
        Assert.Equal(2, Aba(relatorio, "DASHBOARD").Avisos.Count(a => a.Contains("R$ 1.000,00 para R$ 5.000,00")));
    }

    [Theory]
    [InlineData("DASHBOARD")]
    [InlineData("COFRINHOS")]
    [InlineData("ENTRADAS")]
    [InlineData("SAÍDAS")]
    public async Task RF21_SemAbaEsperada_Devolve400ComONomeDaAba(string aba)
    {
        var erro = await Recusado(await Enviar(_planilha.SalvarSemAba(aba)), "arquivo");

        Assert.Contains(aba, erro);
    }

    [Fact]
    public async Task RF21_ArquivoQueNaoEhXlsx_Devolve400()
    {
        await Recusado(await Enviar("isto não é uma planilha"u8.ToArray()), "arquivo");

        // Um zip válido que não é um .xlsx, com o nome certo.
        using var zip = new MemoryStream();
        using (var arquivo = new System.IO.Compression.ZipArchive(zip, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            arquivo.CreateEntry("qualquer.txt");
        }

        await Recusado(await Enviar(zip.ToArray()), "arquivo");
    }

    [Fact]
    public async Task RF21_ArquivoAusenteVazioOuGrande_Devolve400()
    {
        using var semArquivo = new MultipartFormDataContent { { new StringContent("x"), "outro" } };
        await Recusado(await _client.PostAsync("/api/importacao?ano=2027", semArquivo), "arquivo");
        await Recusado(await Enviar([]), "arquivo");
        Assert.Equal(
            ImportacaoService.ArquivoGrandeMessage,
            await Recusado(await Enviar(new byte[ImportacaoService.TamanhoMaximoDoArquivo + 1]), "arquivo"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?ano=1")]
    [InlineData("?ano=9999")]
    public async Task RF21_AnoAusenteOuForaDoIntervalo_Devolve400(string query) =>
        await Recusado(await Enviar(_planilha.Salvar(), query), "ano");

    [Fact]
    public async Task RF21_AnoDepoisDoSeguinteAoAtual_Devolve422_ENadaEhGravado()
    {
        _planilha.SaldosDasContas(10, 10).Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Enviar(_planilha.Salvar(), "?ano=2028")).StatusCode);

        Assert.Empty(await Saidas());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/configuracao")).StatusCode);
    }

    private async Task<HttpResponseMessage> Enviar(byte[] arquivo, string query = "?ano=2027")
    {
        using var conteudo = new ByteArrayContent(arquivo);
        conteudo.Headers.ContentType =
            new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        using var formulario = new MultipartFormDataContent { { conteudo, "arquivo", "ficticia.xlsx" } };
        return await _client.PostAsync($"/api/importacao{query}", formulario);
    }

    private async Task<ImportacaoResponse> Importar()
    {
        var resposta = await Enviar(_planilha.Salvar());
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<ImportacaoResponse>())!;
    }

    private async Task<(int Importadas, int Ignoradas)> Totais()
    {
        var relatorio = await Importar();
        return (relatorio.TotalImportadas, relatorio.TotalIgnoradas);
    }

    private static async Task<string> Recusado(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        return Assert.Single(problema!.Errors[campo]);
    }

    private static RelatorioDaAbaResponse Aba(ImportacaoResponse relatorio, string aba) => relatorio.Abas.Single(a => a.Aba == aba);

    private async Task Configurar(int ano, decimal ari, decimal asafe) =>
        (await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(ano, ari, asafe))).EnsureSuccessStatusCode();

    private async Task<List<CofrinhoResponse>> Cofrinhos() =>
        (await _client.GetFromJsonAsync<List<CofrinhoResponse>>("/api/cofrinhos"))!;

    private async Task<CofrinhoResponse> Cofrinho(string nome) => (await Cofrinhos()).Single(c => c.Nome == nome);

    private async Task<List<SaidaResponse>> Saidas() =>
        (await _client.GetFromJsonAsync<List<SaidaResponse>>("/api/saidas"))!;

    private async Task<(decimal Disponivel, decimal Reservado)> SaldosEm(int mes, Pessoa pessoa)
    {
        var painel = (await _client.GetFromJsonAsync<PainelResponse>($"/api/painel?ano=2027&posicao={mes}&pessoa={(int)pessoa}"))!;
        return (painel.Disponivel, painel.Reservado);
    }

    private async Task<List<T>> Ler<T>(Func<FinanceiroDbContext, IQueryable<T>> consulta)
        where T : class
    {
        await using var context = database.CreateContext(TimeProvider.System);
        return await consulta(context).AsNoTracking().ToListAsync();
    }

    private async Task<List<string?>> Origens() =>
    [
        .. (await Ler(c => c.Entradas)).Select(e => e.OrigemImportacao),
        .. (await Ler(c => c.Saidas)).Select(s => s.OrigemImportacao),
        .. (await Ler(c => c.DepositosCofrinho)).Select(d => d.OrigemImportacao),
    ];
}
