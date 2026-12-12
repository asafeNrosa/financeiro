using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Importacoes;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Tests.Fakes;
using Financeiro.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Importacoes;

/// <summary>
/// T-38: importar a planilha de novo não duplica nem altera o que já foi gravado (B-10, CA-13, D-53), contra o banco
/// <c>financeiro_test</c>. Planilhas fictícias (C-23).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class ReimportacaoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string DiaADia = "Cofrinho Ari - Dia a dia";
    private const string Carro = "Cofrinho Asafe - Carro";
    private const string Abastecer = "Cofrinho Asafe - Abastecer";
    private const string Aporte = "Aporte (Guardar)";

    private readonly PlanilhaFicticia _planilha = new();
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database, new FakeClock(new DateOnly(2026, 12, 12))).EnsureTestDatabase();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _planilha.Dispose();
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task CA13_MesmaPlanilhaDeNovo_NaoCriaNada_ETudoApareceComoJaImportado()
    {
        PlanilhaCompleta();
        var primeira = await Importar();
        Assert.Equal((15, 14, 0, 0, 1), Totais(primeira));
        var antes = await Retrato();

        for (var vez = 2; vez <= 3; vez++)
        {
            var relatorio = await Importar();

            Assert.Equal((15, 0, 14, 0, 1), Totais(relatorio));
            Assert.Equal(antes, await Retrato());
            Assert.Equal([2, 2, 3, 7], relatorio.Abas.Select(a => a.JaImportadas.Count));
            Assert.All(relatorio.Abas, a => Assert.Empty(a.Avisos));
            Assert.Equal([ImportacaoService.DataAviso, ImportacaoService.SemTransferenciasAviso], relatorio.Avisos);
            Assert.Equal(
                new LinhaImportadaResponse(4, "D4", 1, "Salário", 3000m), Aba(relatorio, "ENTRADAS").JaImportadas[0]);
        }
    }

    /// <summary>Cenário principal: a planilha foi atualizada com linhas novas e com meses que estavam vazios.</summary>
    [Fact]
    public async Task CA13_LinhasEMesesNovos_SoElesEntram()
    {
        PlanilhaCompleta();
        await Importar();
        var antes = await Retrato();
        _planilha
            .Entrada(4, "ARI", "Salário", (2, 3000, "PIX Ari"))
            .Entrada(6, "ASAFE", "Bônus", (2, 70, Carro))
            .Saida(4, "CASA", "Aluguel", (3, 1200, "PIX Asafe"))
            .Saida(20, "LAZER", "Show", (2, 90, "Crédito Ari"))
            .Movimento(70, Aporte, (2, 200, DiaADia));

        var relatorio = await Importar();

        Assert.Equal((20, 5, 14, 0, 1), Totais(relatorio));
        Assert.Equal(["F4", "F6"], Aba(relatorio, "ENTRADAS").Importadas.Select(i => i.Celula));
        Assert.Equal(["H4", "F20", "F70"], Aba(relatorio, "SAÍDAS").Importadas.Select(i => i.Celula));
        var depois = await Retrato();
        Assert.Empty(antes.Except(depois));
        Assert.Equal(antes.Count + 6, depois.Count); // a entrada no cofrinho grava dois
        Assert.Contains(ImportacaoService.ExcluidoVoltaAviso, relatorio.Avisos);

        Assert.Equal((20, 0, 19, 0, 1), Totais(await Importar()));
        Assert.Equal(depois, await Retrato());
    }

    /// <summary>D-53: valor, forma ou conta mudou; nada é gravado, e o relatório mostra os dois lados.</summary>
    [Fact]
    public async Task CA13_ValorOuContaMudouNaPlanilha_EhDivergente_SemDuplicarNemSobrescrever()
    {
        _planilha
            .Entrada(4, "ARI", "Salário", (1, 3000, "PIX Ari"))
            .Entrada(5, "OUTROS", "Venda", (1, 50, "PIX Ari"))
            .Entrada(6, "ASAFE", "Benefício", (1, 60, "VR Asafe"))
            .Entrada(7, "ARI", "Rendimento", (1, 70, DiaADia))
            .Entrada(8, "ARI", "Extra", (1, 80, "PIX Ari"))
            .Saida(4, "CASA", "Aluguel", (1, 1200, "PIX Asafe"))
            .Saida(5, "CASA", "Luz", (1, 100, "PIX Ari"))
            .Saida(6, "CASA", "Gás", (1, 110, Carro))
            .Saida(7, "CASA", "Água", (1, 120, null))
            .Movimento(70, Aporte, (1, 200, DiaADia))
            .Movimento(71, Aporte, (1, 300, Carro));
        await Importar();
        var antes = await Retrato();
        _planilha
            .Entrada(4, "ARI", "Salário", (1, 3100.5, "PIX Ari"))
            .Entrada(5, "OUTROS", "Venda", (1, 50, "PIX Asafe"))
            .Entrada(6, "ASAFE", "Benefício", (1, 60, "PIX Asafe"))
            .Entrada(7, "ARI", "Rendimento", (1, 75, DiaADia))
            .Entrada(8, "ARI", "Extra", (1, 80, DiaADia))
            .Saida(4, "CASA", "Aluguel", (1, 1300, "PIX Asafe"))
            .Saida(5, "CASA", "Luz", (1, 100, "Crédito Ari"))
            .Saida(6, "CASA", "Gás", (1, 110, "Cheque"))
            .Saida(7, "CASA", "Água", (1, 120, "PIX Ari"))
            .Movimento(70, Aporte, (1, 250, DiaADia))
            .Movimento(71, Aporte, (1, 300, "Cofrinho Ari - Reserva"));

        var relatorio = await Importar();

        Assert.Equal((11, 0, 0, 11, 0), Totais(relatorio));
        Assert.Equal(antes, await Retrato());
        Assert.Equal(
            [
                new(4, "D4", 1, "Salário", 3000m, 3100.50m, "Conta de Ari", "PIX Ari"),
                new(5, "D5", 1, "Venda", 50m, 50m, "Conta de Ari", "PIX Asafe"),
                new(6, "D6", 1, "Benefício", 60m, 60m, "VR Asafe", "PIX Asafe"),
                new(7, "D7", 1, "Rendimento", 70m, 75m, DiaADia, DiaADia),
                new(8, "D8", 1, "Extra", 80m, 80m, "Conta de Ari, sem depósito em cofrinho", DiaADia),
            ],
            Aba(relatorio, "ENTRADAS").Divergentes);
        Assert.Equal(
            [
                new(4, "D4", 1, "Aluguel", 1200m, 1300m, "PIX Asafe", "PIX Asafe"),
                new(5, "D5", 1, "Luz", 100m, 100m, "PIX Ari", "Crédito Ari"),
                new(6, "D6", 1, "Gás", 110m, 110m, Carro, "Cheque"),
                new(7, "D7", 1, "Água", 120m, 120m, "A definir", "PIX Ari"),
                new(70, "D70", 1, Aporte, 200m, 250m, DiaADia, DiaADia),
                new(71, "D71", 1, Aporte, 300m, 300m, Carro, "Cofrinho Ari - Reserva"),
            ],
            Aba(relatorio, "SAÍDAS").Divergentes);

        // A linha divergente não cria o cartão da forma nova.
        Assert.Empty((await _client.GetFromJsonAsync<List<CartaoResponse>>("/api/cartoes"))!);
    }

    /// <summary>Depois que a pessoa corrige o lançamento pelo app, a linha deixa de ser divergente.</summary>
    [Fact]
    public async Task CA13_DivergenteCorrigidoPeloApp_PassaAJaImportado()
    {
        await Configurar(1000m);
        _planilha.Saida(4, "CASA", "Luz", (1, 100, "PIX Ari"));
        await Importar();
        _planilha.Saida(4, "CASA", "Luz", (1, 130, "PIX Asafe"));
        Assert.Equal((1, 0, 0, 1, 0), Totais(await Importar()));

        var saida = Assert.Single(await Saidas());
        (await _client.PutAsJsonAsync($"/api/saidas/{saida.Id}", new SaidaRequest(
            new DateOnly(2027, 1, 17), saida.CategoriaId, "Conta de luz", 130m, FormaPagamento.Pix, Pessoa.Asafe)))
            .EnsureSuccessStatusCode();

        Assert.Equal((1, 0, 1, 0, 0), Totais(await Importar()));
        Assert.Equal("Conta de luz", Assert.Single(await Saidas()).Descricao);
    }

    /// <summary>
    /// D-53: linhas com a mesma descrição são casadas pela conta e pelo valor antes da posição. Uma linha nova no meio,
    /// junto de um valor alterado, não desloca as outras.
    /// </summary>
    [Fact]
    public async Task B10_LinhaInseridaEntreIguais_NaoDeslocaAsOutras()
    {
        _planilha
            .Saida(4, "CASA", "Café", (1, 10, "PIX Ari"))
            .Saida(5, "CASA", "Café", (1, 20, "PIX Ari"))
            .Movimento(70, Aporte, (1, 200, DiaADia))
            .Movimento(71, Aporte, (1, 100, Carro));
        await Importar();
        _planilha
            .Saida(5, "CASA", "Café", (1, 15, "PIX Ari"))
            .Saida(6, "CASA", "Café", (1, 20, "PIX Ari"))
            .Movimento(70, Aporte, (1, 50, "Cofrinho Ari - Reserva"))
            .Movimento(71, Aporte, (1, 250, DiaADia))
            .Movimento(72, Aporte, (1, 100, Carro));

        _planilha.Cofrinho(5, "Cofrinho Ari - Reserva", "Ari", 1);
        var saidas = Aba(await Importar(), "SAÍDAS");

        Assert.Equal(["D5", "D70"], saidas.Importadas.Select(i => i.Celula));
        Assert.Equal(["D4", "D6", "D72"], saidas.JaImportadas.Select(i => i.Celula));
        var divergente = Assert.Single(saidas.Divergentes);
        Assert.Equal(("D71", 200m, 250m), (divergente.Celula, divergente.ValorGravado, divergente.ValorDaPlanilha));
        Assert.Equal([10m, 15m, 20m], (await Saidas()).Select(s => s.Valor).Order());
        Assert.Equal([50m, 100m, 200m], (await Ler(c => c.DepositosCofrinho)).Select(d => d.Valor).Order());
    }

    /// <summary>O valor que virou texto é ignorado com motivo, e o lançamento dele não é confundido com a linha nova.</summary>
    [Fact]
    public async Task B10_ValorQueFicouInvalido_EhIgnorado_EALinhaNovaEntra()
    {
        _planilha.Saida(4, "CASA", "Café", (1, 10, "PIX Ari"));
        await Importar();
        _planilha.Saida(4, "CASA", "Café", (1, "dez", "PIX Ari")).Saida(5, "CASA", "Café", (1, 30, "PIX Ari"));

        var relatorio = await Importar();

        Assert.Equal((2, 1, 0, 0, 1), Totais(relatorio));
        Assert.Equal([10m, 30m], (await Saidas()).Select(s => s.Valor).Order());
    }

    [Fact]
    public async Task CA13_SaldosECofrinhosIguais_NaoMudamNemAvisam_EOTrocadoEhReportado()
    {
        _planilha
            .SaldosDasContas(1000, 2000)
            .Cofrinho(5, DiaADia, "Ari", 100, 500, "Gastos do dia")
            .Cofrinho(6, Abastecer, "Asafe", 50);
        await Importar();
        var cofrinhos = await Cofrinhos();

        var igual = await Importar();

        Assert.Equal((4, 0, 4, 0, 0), Totais(igual));
        Assert.All(igual.Abas, a => Assert.Empty(a.Avisos));
        Assert.Equal(cofrinhos, await Cofrinhos());

        _planilha.SaldosDasContas(1000, 2500).Cofrinho(6, Abastecer, "Asafe", 80);
        var trocado = await Importar();

        Assert.Equal((4, 2, 2, 0, 0), Totais(trocado));
        Assert.Equal("C6", Assert.Single(Aba(trocado, "DASHBOARD").Importadas).Celula);
        Assert.Contains("R$ 2.000,00 para R$ 2.500,00", Assert.Single(Aba(trocado, "DASHBOARD").Avisos));
        Assert.Contains("R$ 50,00 para R$ 80,00", Assert.Single(Aba(trocado, "COFRINHOS").Avisos));
        Assert.Equal(
            new ConfiguracaoResponse(2027, 1000m, 2500m),
            await _client.GetFromJsonAsync<ConfiguracaoResponse>("/api/configuracao"));
        Assert.Equal(cofrinhos.Count, (await Cofrinhos()).Count);
    }

    /// <summary>D-53 (suposição): a chave mora na linha excluída, então o lançamento volta, com o aviso geral.</summary>
    [Fact]
    public async Task CA13_ExcluidoPeloApp_VoltaASerCriado_ComAviso()
    {
        _planilha
            .Entrada(4, "ARI", "Salário", (1, 3000, "PIX Ari"))
            .Saida(4, "CASA", "Café", (1, 10, "PIX Ari"))
            .Saida(5, "CASA", "Café", (1, 20, "PIX Ari"))
            .Movimento(70, Aporte, (1, 200, DiaADia));
        await Importar();
        var dezReais = (await Saidas()).Single(s => s.Valor == 10m);
        await Excluir($"/api/saidas/{dezReais.Id}");
        await Excluir($"/api/depositos/{Assert.Single(await Ler(c => c.DepositosCofrinho)).Id}");

        var relatorio = await Importar();

        Assert.Equal((4, 2, 2, 0, 0), Totais(relatorio));
        Assert.Equal(["D4", "D70"], Aba(relatorio, "SAÍDAS").Importadas.Select(i => i.Celula));
        Assert.Contains(ImportacaoService.ExcluidoVoltaAviso, relatorio.Avisos);
        Assert.Equal([10m, 20m], (await Saidas()).Select(s => s.Valor).Order());
        Assert.Single(await Ler(c => c.DepositosCofrinho));
    }

    /// <summary>D-53: da entrada num cofrinho, a entrada excluída volta; sem o depósito, a célula é divergente.</summary>
    [Fact]
    public async Task CA13_EntradaEmCofrinho_ComUmDosDoisExcluido_NaoDuplicaOOutro()
    {
        _planilha
            .Entrada(4, "ARI", "Rendimento", (1, 70, DiaADia))
            .Entrada(5, "ASAFE", "Bônus", (1, 30, Carro));
        await Importar();
        await Excluir($"/api/entradas/{(await Ler(c => c.Entradas)).Single(e => e.Valor == 70m).Id}");
        await Excluir($"/api/depositos/{(await Ler(c => c.DepositosCofrinho)).Single(d => d.Valor == 30m).Id}");

        var relatorio = await Importar();

        Assert.Equal((2, 1, 0, 1, 0), Totais(relatorio));
        var entradas = Aba(relatorio, "ENTRADAS");
        Assert.Equal("D4", Assert.Single(entradas.Importadas).Celula);
        Assert.StartsWith("D4: a entrada tinha sido excluída", Assert.Single(entradas.Avisos));
        Assert.Equal("Conta de Asafe, sem depósito em cofrinho", Assert.Single(entradas.Divergentes).ContaGravada);
        Assert.Equal([30m, 70m], (await Ler(c => c.Entradas)).Select(e => e.Valor).Order());
        Assert.Equal([70m], (await Ler(c => c.DepositosCofrinho)).Select(d => d.Valor));
        Assert.Equal((2, 0, 1, 1, 0), Totais(await Importar()));
    }

    /// <summary>O que já entrou continua "já importado" mesmo com a categoria ou o cofrinho desativado e o cartão renomeado.</summary>
    [Fact]
    public async Task CA13_CadastroAlteradoDepois_ContinuaJaImportado()
    {
        _planilha
            .Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"))
            .Saida(5, "LAZER", "Passeio", (1, 20, Carro))
            .Saida(6, "LAZER", "Cinema", (1, 30, "Crédito Ari"))
            .Movimento(70, Aporte, (1, 40, Carro));
        await Importar();
        var cartao = Assert.Single((await _client.GetFromJsonAsync<List<CartaoResponse>>("/api/cartoes"))!);
        (await _client.PostAsync("/api/categorias/1/desativar", null)).EnsureSuccessStatusCode();
        (await _client.PostAsync($"/api/cofrinhos/{(await Cofrinhos()).Single(c => c.Nome == Carro).Id}/desativar", null))
            .EnsureSuccessStatusCode();
        (await _client.PutAsJsonAsync($"/api/cartoes/{cartao.Id}", new EditarCartaoRequest("Cartão novo", cartao.Pessoa, null, null)))
            .EnsureSuccessStatusCode();

        Assert.Equal((4, 0, 4, 0, 0), Totais(await Importar()));

        Assert.Single((await _client.GetFromJsonAsync<List<CartaoResponse>>("/api/cartoes"))!);
    }

    /// <summary>C-28: a mesma planilha em outro ano é outro conjunto de lançamentos.</summary>
    [Fact]
    public async Task B10_OutroAno_NaoEhReconhecidoComoJaImportado()
    {
        _planilha.Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));
        await Importar();

        Assert.Equal((1, 1, 0, 0, 0), Totais(await Importar(2026)));
        Assert.Equal([2026, 2027], (await Saidas()).Select(s => s.Data.Year).Order());
    }

    /// <summary>D-53: a chave da T-37 incluía o valor. Recusar é melhor que duplicar.</summary>
    [Fact]
    public async Task B10_ChaveNoFormatoAntigo_Devolve422_ENadaEhGravado()
    {
        await using (var context = database.CreateContext(TimeProvider.System))
        {
            context.Saidas.Add(Saida.Criar(
                new DateOnly(2027, 1, 1), 1, "Aluguel", 10m, FormaPagamento.Pix, Pessoa.Ari,
                origemImportacao: $"planilha:2027-01:saidas:{new string('a', 64)}"));
            await context.SaveChangesAsync();
        }

        _planilha.SaldosDasContas(10, 10).Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));

        await Recusada(await Enviar(_client), ImportacaoService.ChaveAntigaMessage);

        Assert.Single(await Saidas());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/configuracao")).StatusCode);
        Assert.Equal((3, 3, 0, 0, 0), Totais(await Importar(2026)));
    }

    /// <summary>
    /// B-10, D-48 e D-49: as duas leem o banco antes de qualquer uma gravar. Uma grava tudo; a outra recebe 422 e não
    /// deixa nada, seja qual for a primeira gravação a colidir.
    /// </summary>
    [Theory]
    [InlineData("lançamentos")]
    [InlineData("entrada em cofrinho")]
    [InlineData("cofrinho existente")]
    [InlineData("cofrinho novo")]
    [InlineData("saldo já gravado")]
    [InlineData("tudo")]
    public async Task CA13_DuasImportacoesSimultaneas_UmaGrava_AOutraRecebe422(string cenario)
    {
        switch (cenario)
        {
            case "lançamentos":
                _planilha.Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"), (2, 10, "PIX Ari"));
                break;
            case "entrada em cofrinho":
                _planilha.Entrada(4, "ARI", "Rendimento", (1, 70, DiaADia));
                break;
            case "cofrinho existente":
                _planilha.Cofrinho(5, DiaADia, "Ari", 100).Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));
                break;
            case "cofrinho novo":
                _planilha.Cofrinho(5, Abastecer, "Asafe", 100).Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));
                break;
            case "saldo já gravado":
                await Configurar(1m);
                _planilha.SaldosDasContas(10, 20).Saida(4, "CASA", "Aluguel", (1, 10, "PIX Ari"));
                break;
            default:
                PlanilhaCompleta();
                break;
        }

        var encontro = new Encontro(participantes: 2);
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var original = services.Single(d => d.ServiceType == typeof(IConfiguracaoRepository));
            services.Remove(original);
            services.AddScoped<IConfiguracaoRepository>(provider => new LeituraSimultanea(
                (IConfiguracaoRepository)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!), encontro));
        }));
        using var client = factory.CreateClient();

        var respostas = await Task.WhenAll(Enviar(client), Enviar(client));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity], respostas.Select(r => r.StatusCode).Order());
        var aceita = (await respostas.Single(r => r.IsSuccessStatusCode).Content.ReadFromJsonAsync<ImportacaoResponse>())!;
        if (cenario is not "tudo") // nesse, a primeira colisão é a do D-26, com a mensagem da configuração
        {
            await Recusada(respostas.Single(r => !r.IsSuccessStatusCode), ImportacaoService.ImportacaoSimultaneaMessage);
        }

        // Só uma gravou, e por inteiro: a mesma planilha, agora, está toda importada.
        var antes = await Retrato();
        var lancamentos = aceita.Abas.Where(a => a.Aba is "ENTRADAS" or "SAÍDAS").Sum(a => a.Importadas.Count);
        Assert.Equal(lancamentos + Aba(aceita, "ENTRADAS").Avisos.Count, antes.Count);
        Assert.Equal(
            (aceita.TotalLidas, 0, aceita.TotalImportadas, 0, aceita.TotalIgnoradas), Totais(await Importar()));
        Assert.Equal(antes, await Retrato());
    }

    /// <summary>15 células: 2 saldos, 2 cofrinhos, 3 entradas (uma num cofrinho), 5 saídas, 2 aportes e 1 resgate ignorado.</summary>
    private void PlanilhaCompleta() =>
        _planilha
            .SaldosDasContas(1000.50, 2000)
            .Cofrinho(5, DiaADia, "Ari", 100, 500, "Gastos do dia")
            .Cofrinho(6, Abastecer, "Asafe", 50)
            .Entrada(4, "ARI", "Salário", (1, 3000, "PIX Ari"))
            .Entrada(5, "OUTROS", "Rendimento", (1, 70, DiaADia), (2, 70, DiaADia))
            .Saida(4, "CASA", "Aluguel", (1, 1200, "PIX Asafe"), (2, 1200, "PIX Asafe"))
            .Saida(5, "ABASTECIMENTOS", "Gasolina", (1, 99.9, Abastecer))
            .Saida(6, "CARTÃO ARI", "Loja", (1, 40, "Crédito Ari"))
            .Saida(7, "CASA", "Sem forma", (5, 80, null))
            .Movimento(70, Aporte, (1, 200, DiaADia))
            .Movimento(71, Aporte, (1, 200, Carro))
            .Movimento(72, "Resgate (Usar)", (1, 40, DiaADia));

    private async Task<HttpResponseMessage> Enviar(HttpClient client, int ano = 2027)
    {
        using var conteudo = new ByteArrayContent(_planilha.Salvar());
        using var formulario = new MultipartFormDataContent { { conteudo, "arquivo", "ficticia.xlsx" } };
        return await client.PostAsync($"/api/importacao?ano={ano}", formulario);
    }

    /// <summary>Importa e confere, em toda importação destes testes, que a contagem fecha por aba e no total.</summary>
    private async Task<ImportacaoResponse> Importar(int ano = 2027)
    {
        var resposta = await Enviar(_client, ano);
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        var relatorio = (await resposta.Content.ReadFromJsonAsync<ImportacaoResponse>())!;
        Assert.All(relatorio.Abas, a => Assert.Equal(
            a.Lidas, a.Importadas.Count + a.JaImportadas.Count + a.Divergentes.Count + a.Ignoradas.Count));
        Assert.Equal(
            relatorio.TotalLidas,
            relatorio.TotalImportadas + relatorio.TotalJaImportadas + relatorio.TotalDivergentes + relatorio.TotalIgnoradas);
        Assert.Equal(relatorio.TotalLidas, relatorio.Abas.Sum(a => a.Lidas));
        return relatorio;
    }

    private static (int Lidas, int Importadas, int JaImportadas, int Divergentes, int Ignoradas) Totais(ImportacaoResponse r) =>
        (r.TotalLidas, r.TotalImportadas, r.TotalJaImportadas, r.TotalDivergentes, r.TotalIgnoradas);

    private static RelatorioDaAbaResponse Aba(ImportacaoResponse relatorio, string aba) => relatorio.Abas.Single(a => a.Aba == aba);

    private static async Task Recusada(HttpResponseMessage resposta, string mensagem)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(mensagem, (await resposta.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
    }

    private async Task Configurar(decimal saldo) =>
        (await _client.PutAsJsonAsync("/api/configuracao", new ConfiguracaoRequest(2027, saldo, saldo))).EnsureSuccessStatusCode();

    private async Task Excluir(string url) =>
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);

    private async Task<List<CofrinhoResponse>> Cofrinhos() =>
        (await _client.GetFromJsonAsync<List<CofrinhoResponse>>("/api/cofrinhos"))!;

    private async Task<List<SaidaResponse>> Saidas() =>
        (await _client.GetFromJsonAsync<List<SaidaResponse>>("/api/saidas"))!;

    /// <summary>Todos os lançamentos, com o id e o que a importação grava, para comparar o antes e o depois.</summary>
    private async Task<List<string>> Retrato() =>
    [
        .. (await Ler(c => c.Entradas)).OrderBy(e => e.Id)
            .Select(e => $"E {e.Id} {e.Data} {e.Tipo} {e.Valor} {e.Pessoa} {e.Descricao} {e.OrigemImportacao}"),
        .. (await Ler(c => c.Saidas)).OrderBy(s => s.Id)
            .Select(s => $"S {s.Id} {s.Data} {s.CategoriaId} {s.Valor} {s.FormaPagamento} {s.Pessoa} {s.CartaoId} " +
                $"{s.CofrinhoId} {s.Descricao} {s.OrigemImportacao}"),
        .. (await Ler(c => c.DepositosCofrinho)).OrderBy(d => d.Id)
            .Select(d => $"D {d.Id} {d.Data} {d.Valor} {d.CofrinhoId} {d.ContaOrigem} {d.OrigemImportacao}"),
    ];

    private async Task<List<T>> Ler<T>(Func<FinanceiroDbContext, IQueryable<T>> consulta)
        where T : class
    {
        await using var context = database.CreateContext(TimeProvider.System);
        return await consulta(context).AsNoTracking().ToListAsync();
    }

    /// <summary>Segura quem chega até que todos os participantes tenham chegado; depois, deixa passar sempre.</summary>
    private sealed class Encontro(int participantes)
    {
        private readonly TaskCompletionSource _todosChegaram = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _faltam = participantes;

        public Task ChegarAsync()
        {
            if (Interlocked.Decrement(ref _faltam) == 0)
            {
                _todosChegaram.TrySetResult();
            }

            return _todosChegaram.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    /// <summary>
    /// A leitura da configuração é a primeira da transação: depois dela, as duas importações enxergam o banco como estava
    /// antes de qualquer gravação.
    /// </summary>
    private sealed class LeituraSimultanea(IConfiguracaoRepository original, Encontro encontro) : IConfiguracaoRepository
    {
        public async Task<Configuracao?> GetAsync(CancellationToken cancellationToken = default)
        {
            var configuracao = await original.GetAsync(cancellationToken);
            await encontro.ChegarAsync();
            return configuracao;
        }

        public Task AddAsync(Configuracao entity, CancellationToken cancellationToken = default) =>
            original.AddAsync(entity, cancellationToken);

        public Task UpdateAsync(Configuracao entity, CancellationToken cancellationToken = default) =>
            original.UpdateAsync(entity, cancellationToken);
    }
}
