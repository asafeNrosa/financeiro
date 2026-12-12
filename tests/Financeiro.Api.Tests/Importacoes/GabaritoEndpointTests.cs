using System.Net.Http.Json;
using Financeiro.Api.Tests.Persistence;
using Financeiro.Application.Cartoes;
using Financeiro.Application.Cofrinhos;
using Financeiro.Application.Faturas;
using Financeiro.Application.Importacoes;
using Financeiro.Application.Paineis;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Tests.Fakes;

namespace Financeiro.Api.Tests.Importacoes;

/// <summary>
/// T-39: o gabarito (CA-12, C-17). Importa uma planilha fictícia (C-23), com cartões sem dias (D-10), e confere pela API
/// os saldos e o Comprometido contra valores calculados <b>à mão</b> com as fórmulas da spec (RN-02 a RN-13). As contas
/// estão nos comentários; nenhum valor esperado vem do código testado. Cada teste roda depois de uma importação e
/// depois de importar a mesma planilha de novo: os números são os mesmos (CA-13).
/// </summary>
/// <remarks>
/// Os lançamentos, por mês (a conta de cada um está entre parênteses):
/// <code>
///                                          jan   fev   mar   abr   mai   jun
/// Entradas
///   Salário Ari       (Ari)               3000  3000  3000
///   Salário Asafe     (Asafe)             4000  4000  4000
///   Vale refeição     (VR Asafe)           500   500
///   Venda, OUTROS     (Ari)                      600
///   Reembolso, OUTROS (Asafe)                          250
///   Rendimento        (cofrinho Dia a dia)        50                      entra na conta da Ari e sai para o cofrinho
/// Saídas
///   Aluguel           (PIX Asafe)         1000  1000  1000
///   Água              (Débito Ari)         100   100
///   Restaurante       (VR Asafe)           200   300
///   Feira             (Dinheiro)            80                            não sai de nenhuma conta
///   Aniversário       (A definir)                 90                      não sai de nenhuma conta
///   Oficina           (cofrinho Carro)           150                      sai só do cofrinho
///   Moto, FINANC.     (PIX Ari)            500   500   500   500   500   500   dívida
///   Acordo, RENEG.    (Débito Asafe)       400   400   400   400               dívida
///   Loja velha, RENEG.(A definir)                      250   250               dívida, sem conta
///   Notebook, FINANC. (Crédito Asafe)            300   300   300               dívida e fatura: conta uma vez só
///   Dentista          (Crédito Ari)        120         120                     fatura
///   Loja, CARTÃO ARI  (Crédito Ari)         70    70    70                     fatura
///   Livros, C. ASAFE  (Crédito Asafe)             60                60         fatura
/// Aportes
///   para Dia a dia    (Ari)                200               100
///   para Carro        (Asafe)                    300
/// Resgate (ignorado)                                    50
/// </code>
/// </remarks>
[Collection(TestDatabaseCollection.Name)]
public sealed class GabaritoEndpointTests(TestDatabaseFixture database) : IAsyncLifetime
{
    private const string DiaADia = "Cofrinho Ari - Dia a dia";
    private const string Carro = "Cofrinho Asafe - Carro";

    private readonly PlanilhaFicticia _planilha = new();
    private TestApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await database.ResetAsync();
        _factory = new TestApiFactory(database, new FakeClock(new DateOnly(2026, 12, 12))).EnsureTestDatabase();
        _client = _factory.CreateClient();
        _planilha
            .SaldosDasContas(1000, 2000)
            .Cofrinho(5, DiaADia, "Ari", 100)
            .Cofrinho(6, Carro, "Asafe", 200, 1000)
            .Entrada(4, "ARI", "Salário", (1, 3000, "PIX Ari"), (2, 3000, "PIX Ari"), (3, 3000, "PIX Ari"))
            .Entrada(5, "ASAFE", "Salário", (1, 4000, "PIX Asafe"), (2, 4000, "PIX Asafe"), (3, 4000, "PIX Asafe"))
            .Entrada(6, "ASAFE", "Vale refeição", (1, 500, "VR Asafe"), (2, 500, "VR Asafe"))
            .Entrada(7, "OUTROS", "Venda", (2, 600, "PIX Ari"))
            .Entrada(8, "OUTROS", "Reembolso", (3, 250, "PIX Asafe"))
            .Entrada(9, "ARI", "Rendimento", (2, 50, DiaADia))
            .Saida(4, "CASA", "Aluguel", (1, 1000, "PIX Asafe"), (2, 1000, "PIX Asafe"), (3, 1000, "PIX Asafe"))
            .Saida(5, "CASA", "Água", (1, 100, "Débito Ari"), (2, 100, "Débito Ari"))
            .Saida(6, "ALIMENTAÇÃO", "Restaurante", (1, 200, "VR Asafe"), (2, 300, "VR Asafe"))
            .Saida(7, "LAZER", "Feira", (1, 80, "Dinheiro"))
            .Saida(8, "PRESENTES", "Aniversário", (2, 90, null))
            .Saida(9, "VEÍCULOS", "Oficina", (2, 150, Carro))
            .Saida(10, "FINANCIAMENTO", "Moto",
                (1, 500, "PIX Ari"), (2, 500, "PIX Ari"), (3, 500, "PIX Ari"),
                (4, 500, "PIX Ari"), (5, 500, "PIX Ari"), (6, 500, "PIX Ari"))
            .Saida(11, "RENEGOCIAÇÕES", "Acordo",
                (1, 400, "Débito Asafe"), (2, 400, "Débito Asafe"), (3, 400, "Débito Asafe"), (4, 400, "Débito Asafe"))
            .Saida(12, "RENEGOCIAÇÕES", "Loja velha", (3, 250, null), (4, 250, null))
            .Saida(13, "FINANCIAMENTO", "Notebook",
                (2, 300, "Crédito Asafe"), (3, 300, "Crédito Asafe"), (4, 300, "Crédito Asafe"))
            .Saida(14, "SAÚDE", "Dentista", (1, 120, "Crédito Ari"), (3, 120, "Crédito Ari"))
            .Saida(15, "CARTÃO ARI", "Loja", (1, 70, "Crédito Ari"), (2, 70, "Crédito Ari"), (3, 70, "Crédito Ari"))
            .Saida(16, "CARTÃO ASAFE", "Livros", (2, 60, "Crédito Asafe"), (5, 60, "Crédito Asafe"))
            .Movimento(70, "Aporte (Guardar)", (1, 200, DiaADia), (2, 300, Carro), (4, 100, DiaADia))
            .Movimento(71, "Resgate (Usar)", (3, 50, Carro));
    }

    public async Task DisposeAsync()
    {
        _planilha.Dispose();
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    /// <summary>RN-02, RN-03 e RN-08 (compatibilidade): a fatura sai da conta no mês da compra.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CA12_SaldoDeCadaConta_BateComOGabarito(int importacoes)
    {
        await Importar(importacoes);

        // Ari
        //   início = 1000
        //   jan = 1000 + 3000 − 100 (água) − 500 (moto) − 120 (dentista) − 70 (loja) − 200 (aporte)        = 3010
        //   fev = 3010 + 3000 + 600 (venda) + 50 − 50 (rendimento) − 100 (água) − 500 (moto) − 70 (loja)   = 5940
        //   mar = 5940 + 3000 − 500 (moto) − 120 (dentista) − 70 (loja)                                    = 8250
        //   abr = 8250 − 500 (moto) − 100 (aporte)                                                         = 7650
        //   mai = 7650 − 500 (moto)                                                                        = 7150
        //   jun = 7150 − 500 (moto)                                                                        = 6650
        Assert.Equal(
            [1000m, 3010m, 5940m, 8250m, 7650m, 7150m, 6650m],
            (await PorPosicao(Pessoa.Ari)).Select(p => p.Disponivel));

        // Asafe
        //   início = 2000
        //   jan = 2000 + 4000 + 500 (VR) − 1000 (aluguel) − 200 (restaurante) − 400 (acordo)               = 4900
        //   fev = 4900 + 4000 + 500 (VR) − 1000 (aluguel) − 300 (restaurante) − 400 (acordo)
        //              − 300 (notebook) − 60 (livros) − 300 (aporte)                                       = 7040
        //   mar = 7040 + 4000 + 250 (reembolso) − 1000 (aluguel) − 400 (acordo) − 300 (notebook)           = 9590
        //   abr = 9590 − 400 (acordo) − 300 (notebook)                                                     = 8890
        //   mai = 8890 − 60 (livros)                                                                       = 8830
        //   jun = 8830
        Assert.Equal(
            [2000m, 4900m, 7040m, 9590m, 8890m, 8830m, 8830m],
            (await PorPosicao(Pessoa.Asafe)).Select(p => p.Disponivel));
    }

    /// <summary>RN-04, RN-06 e RN-07. O resgate de março é ignorado, então não tira os 50 do cofrinho Carro.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CA12_SaldoDeCadaCofrinho_BateComOGabarito(int importacoes)
    {
        await Importar(importacoes);

        // Dia a dia, sem meta: início = 100; jan = 100 + 200 = 300; fev = 300 + 50 (rendimento) = 350; mar = 350;
        //                      abr = 350 + 100 = 450
        Assert.Equal(
            [(100m, 0m), (300m, 0m), (350m, 0m), (350m, 0m), (450m, 0m)],
            await SaldosDoCofrinho(DiaADia));

        // Carro, meta 1000: início = 200; jan = 200; fev = 200 + 300 (aporte) − 150 (oficina) = 350; mar = 350; abr = 350
        //                   percentual = 200 ÷ 1000 = 0,20 e 350 ÷ 1000 = 0,35
        Assert.Equal(
            [(200m, 0.20m), (200m, 0.20m), (350m, 0.35m), (350m, 0.35m), (350m, 0.35m)],
            await SaldosDoCofrinho(Carro));
    }

    /// <summary>RN-09 a RN-13, no início do ano e no fim de cada mês, de janeiro a junho.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CA12_IndicadoresPorPosicao_BatemComOGabarito(int importacoes)
    {
        await Importar(importacoes);

        // Disponível = conta da Ari + conta do Asafe
        //   1000 + 2000 = 3000 | 3010 + 4900 = 7910 | 5940 + 7040 = 12980 | 8250 + 9590 = 17840
        //   7650 + 8890 = 16540 | 7150 + 8830 = 15980 | 6650 + 8830 = 15480
        // Reservado = Dia a dia + Carro
        //   100 + 200 = 300 | 300 + 200 = 500 | 350 + 350 = 700 | 350 + 350 = 700 | 450 + 350 = 800 | 800 | 800
        //
        // Dívidas (Financiamento e Renegociações) e faturas de cada mês:
        //   jan = 500 (moto) + 400 (acordo) + 120 (dentista) + 70 (loja)                                        = 1090
        //   fev = 500 (moto) + 400 (acordo) + 300 (notebook) + 70 (loja) + 60 (livros)                          = 1330
        //   mar = 500 (moto) + 400 (acordo) + 250 (loja velha) + 300 (notebook) + 120 (dentista) + 70 (loja)    = 1640
        //   abr = 500 (moto) + 400 (acordo) + 250 (loja velha) + 300 (notebook)                                 = 1450
        //   mai = 500 (moto) + 60 (livros)                                                                      =  560
        //   jun = 500 (moto)                                                                                    =  500
        // Comprometido = soma dos meses posteriores à posição
        //   início = 1090 + 1330 + 1640 + 1450 + 560 + 500 = 6570
        //   jan = 6570 − 1090 = 5480 | fev = 5480 − 1330 = 4150 | mar = 4150 − 1640 = 2510
        //   abr = 2510 − 1450 = 1060 | mai = 1060 − 560 = 500   | jun = 500 − 500 = 0
        //
        // Patrimônio = Disponível + Reservado; Saldo livre = Disponível − Comprometido (negativo no início: 3000 − 6570)
        (decimal Disponivel, decimal Reservado, decimal Comprometido, decimal Patrimonio, decimal SaldoLivre)[] gabarito =
        [
            (3000m, 300m, 6570m, 3300m, -3570m), // início
            (7910m, 500m, 5480m, 8410m, 2430m), // jan
            (12980m, 700m, 4150m, 13680m, 8830m), // fev
            (17840m, 700m, 2510m, 18540m, 15330m), // mar
            (16540m, 800m, 1060m, 17340m, 15480m), // abr
            (15980m, 800m, 500m, 16780m, 15480m), // mai
            (15480m, 800m, 0m, 16280m, 15480m), // jun
        ];

        Assert.Equal(
            gabarito,
            (await PorPosicao()).Select(p => (p.Disponivel, p.Reservado, p.Comprometido, p.Patrimonio, p.SaldoLivre)));
    }

    /// <summary>RF-15 e D-42: total lançado no período, em qualquer forma; aporte não é entrada nem saída.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CA12_TotaisDeEntradasESaidas_BatemComOGabarito(int importacoes)
    {
        await Importar(importacoes);

        // Entradas
        //   jan = 3000 + 4000 + 500 = 7500 | fev = 3000 + 4000 + 500 + 600 + 50 = 8150 | mar = 3000 + 4000 + 250 = 7250
        //   ano = 7500 + 8150 + 7250 = 22900
        // Saídas
        //   jan = 1000 + 100 + 200 + 80 + 500 + 400 + 120 + 70                  = 2470
        //   fev = 1000 + 100 + 300 + 90 + 150 + 500 + 400 + 300 + 70 + 60       = 2970
        //   mar = 1000 + 500 + 400 + 250 + 300 + 120 + 70                       = 2640
        //   abr = 500 + 400 + 250 + 300                                         = 1450
        //   ano = 2470 + 2970 + 2640 + 1450 + 560 (mai) + 500 (jun)             = 10590
        //
        // Prova real: patrimônio final = 3300 (inicial) + 22900 − 10590 + 80 (feira) + 90 (aniversário) + 500 (loja velha),
        // porque as três últimas não saem de conta nem de cofrinho = 16280, o mesmo de junho no outro teste.
        Assert.Equal((7500m, 2470m), await Totais("&mes=1"));
        Assert.Equal((8150m, 2970m), await Totais("&mes=2"));
        Assert.Equal((7250m, 2640m), await Totais("&mes=3"));
        Assert.Equal((0m, 1450m), await Totais("&mes=4"));
        Assert.Equal((22900m, 10590m), await Totais(string.Empty));
    }

    /// <summary>RN-08 e D-10: cartões sem dias; a fatura de cada mês é a soma das compras do mês.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CA12_FaturasDosCartoes_BatemComOGabarito(int importacoes)
    {
        await Importar(importacoes);

        var cartoes = (await _client.GetFromJsonAsync<List<CartaoResponse>>("/api/cartoes"))!;
        Assert.Equal(["Crédito Ari", "Crédito Asafe"], cartoes.Select(c => c.Nome));
        Assert.All(cartoes, c => Assert.Equal((null, null), (c.DiaFechamento, c.DiaVencimento)));

        // Ari: jan = 120 (dentista) + 70 (loja) = 190 | fev = 70 (loja) | mar = 120 + 70 = 190
        Assert.Equal([(1, 190m, 2), (2, 70m, 1), (3, 190m, 2)], await Faturas(cartoes[0].Id));

        // Asafe: fev = 300 (notebook) + 60 (livros) = 360 | mar = 300 | abr = 300 | mai = 60 (livros)
        Assert.Equal([(2, 360m, 2), (3, 300m, 1), (4, 300m, 1), (5, 60m, 1)], await Faturas(cartoes[1].Id));
    }

    /// <summary>
    /// D-53: lidas = importadas + já importadas + divergentes + ignoradas. Contado à mão, por célula com valor:
    /// DASHBOARD 2; COFRINHOS 2; ENTRADAS 3 + 3 + 2 + 1 + 1 + 1 = 11;
    /// SAÍDAS 3 + 2 + 2 + 1 + 1 + 1 + 6 + 4 + 2 + 3 + 2 + 3 + 2 = 32, mais 3 aportes = 35, mais o resgate = 36.
    /// Total = 2 + 2 + 11 + 36 = 51, das quais 50 entram e 1 (o resgate) é ignorada.
    /// </summary>
    [Fact]
    public async Task CA12_Relatorio_ContaTodasAsCelulas_EOResgateEhIgnoradoComMotivo()
    {
        foreach (var (importadas, jaImportadas) in new[] { (50, 0), (0, 50) })
        {
            var relatorio = await Importar();

            Assert.Equal(
                (51, importadas, jaImportadas, 0, 1),
                (relatorio.TotalLidas, relatorio.TotalImportadas, relatorio.TotalJaImportadas,
                    relatorio.TotalDivergentes, relatorio.TotalIgnoradas));
            Assert.Equal(
                [("DASHBOARD", 2), ("COFRINHOS", 2), ("ENTRADAS", 11), ("SAÍDAS", 36)],
                relatorio.Abas.Select(a => (a.Aba, a.Lidas)));
            Assert.Equal(
                new LinhaIgnoradaResponse(71, "H71", 3, "Resgate (Usar)", "50", "Resgate não suportado."),
                Assert.Single(relatorio.Abas.SelectMany(a => a.Ignoradas)));
        }
    }

    private async Task Importar(int vezes)
    {
        for (var vez = 1; vez <= vezes; vez++)
        {
            await Importar();
        }
    }

    private async Task<ImportacaoResponse> Importar()
    {
        using var conteudo = new ByteArrayContent(_planilha.Salvar());
        using var formulario = new MultipartFormDataContent { { conteudo, "arquivo", "ficticia.xlsx" } };
        var resposta = await _client.PostAsync("/api/importacao?ano=2027", formulario);
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<ImportacaoResponse>())!;
    }

    private async Task<PainelResponse> Painel(string filtros) =>
        (await _client.GetFromJsonAsync<PainelResponse>($"/api/painel?ano=2027{filtros}"))!;

    /// <summary>O painel no início do ano e no fim de cada mês, de janeiro a junho.</summary>
    private async Task<List<PainelResponse>> PorPosicao(Pessoa? pessoa = null)
    {
        var paineis = new List<PainelResponse>();
        foreach (var posicao in new[] { "inicio", "1", "2", "3", "4", "5", "6" })
        {
            paineis.Add(await Painel($"&posicao={posicao}" + (pessoa is null ? string.Empty : $"&pessoa={(int)pessoa}")));
        }

        return paineis;
    }

    private async Task<(decimal Entradas, decimal Saidas)> Totais(string periodo)
    {
        var painel = await Painel(periodo);
        return (painel.Entradas, painel.Saidas);
    }

    /// <summary>O saldo e o percentual da meta no início do ano e no fim de janeiro, fevereiro, março e abril.</summary>
    private async Task<List<(decimal Saldo, decimal PercentualMeta)>> SaldosDoCofrinho(string nome)
    {
        var id = (await _client.GetFromJsonAsync<List<CofrinhoResponse>>("/api/cofrinhos"))!.Single(c => c.Nome == nome).Id;
        var saldos = new List<(decimal, decimal)>();
        foreach (var data in new[] { "2026-12-31", "2027-01-31", "2027-02-28", "2027-03-31", "2027-04-30" })
        {
            var saldo = (await _client.GetFromJsonAsync<SaldoCofrinhoResponse>($"/api/cofrinhos/{id}/saldo?data={data}"))!;
            saldos.Add((saldo.Saldo, saldo.PercentualMeta));
        }

        return saldos;
    }

    private async Task<IEnumerable<(int Mes, decimal Total, int Compras)>> Faturas(int cartaoId) =>
        (await _client.GetFromJsonAsync<List<FaturaResponse>>($"/api/cartoes/{cartaoId}/faturas?ano=2027"))!
            .Select(f => (f.MesReferencia.Month, f.Total, f.Compras.Count));
}
