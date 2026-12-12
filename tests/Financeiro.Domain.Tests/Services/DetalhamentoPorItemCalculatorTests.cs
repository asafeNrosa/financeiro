using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

/// <summary>T-33: detalhamento das saídas por item (H-13, RN-15, CA-09, D-45).</summary>
public class DetalhamentoPorItemCalculatorTests
{
    private const int Casa = 1;
    private const int Veiculos = 2;

    private static readonly DateOnly De = new(2027, 1, 1);
    private static readonly DateOnly Ate = new(2027, 1, 31);

    private static Saida NovaSaida(string descricao, decimal valor, int categoriaId = Veiculos, DateOnly? data = null) =>
        Saida.Criar(data ?? De, categoriaId, descricao, valor, FormaPagamento.Pix, Pessoa.Ari);

    private static IReadOnlyList<ItemDoDetalhamento> Detalhar(IEnumerable<Saida> saidas, FiltroPainel? filtro = null) =>
        DetalhamentoPorItemCalculator.Calcular(De, Ate, saidas, [], filtro ?? new FiltroPainel());

    /// <summary>Itens de valor 1 a <paramref name="quantidade"/>: "Item 01" vale 1 e assim por diante.</summary>
    private static List<Saida> NovosItens(int quantidade) =>
        Enumerable.Range(1, quantidade).Select(i => NovaSaida($"Item {i:00}", i)).ToList();

    [Fact]
    public void CA09_MesmaDescricaoEMesmaCategoria_SaoSomadas()
    {
        Saida[] saidas =
        [
            NovaSaida("Mecânica carro", 612.50m),
            NovaSaida("Mecânica carro", 176m, data: Ate),
            NovaSaida("Mecânica carro", 50m, data: Ate.AddDays(1)), // fora do mês
            NovaSaida("Aluguel", 1000m, Casa),
        ];

        var item = Assert.Single(Detalhar(saidas, new FiltroPainel(CategoriaId: Veiculos)));

        Assert.Equal(new ItemDoDetalhamento("Mecânica carro", Veiculos, 788.50m, 1m), item);
    }

    [Fact]
    public void RN15_OrdenaPorValorDecrescente_ComPercentualEmFracao()
    {
        Assert.Equal(
            [
                new ItemDoDetalhamento("Bateria", Veiculos, 75m, 0.75m),
                new ItemDoDetalhamento("Abastecimento", Veiculos, 25m, 0.25m),
            ],
            Detalhar([NovaSaida("Abastecimento", 25m), NovaSaida("Bateria", 75m)]));
    }

    [Fact]
    public void RN15_MesmaDescricaoEmCategoriasDiferentes_SaoDoisItens()
    {
        Assert.Equal(
            [
                new ItemDoDetalhamento("Seguro", Veiculos, 3m, 0.75m),
                new ItemDoDetalhamento("Seguro", Casa, 1m, 0.25m),
            ],
            Detalhar([NovaSaida("Seguro", 1m, Casa), NovaSaida("Seguro", 3m)]));
    }

    /// <summary>D-45: vale a grafia do lançamento mais recente, em qualquer ordem de leitura.</summary>
    [Fact]
    public void RN15_MaiusculasAcentosEEspacosNasPontas_NaoDiferenciamItens()
    {
        Saida[] saidas =
        [
            NovaSaida("MECANICA CARRO", 1m, data: De.AddDays(1)),
            NovaSaida("  Mecânica carro ", 2m, data: De.AddDays(5)),
            NovaSaida("mecânica Carro", 4m, data: De.AddDays(2)),
        ];
        ItemDoDetalhamento[] esperado = [new("Mecânica carro", Veiculos, 7m, 1m)];

        Assert.Equal(esperado, Detalhar(saidas));
        Assert.Equal(esperado, Detalhar(saidas.Reverse()));
    }

    [Fact]
    public void RN15_EspacoNoMeio_DiferenciaItens() =>
        Assert.Equal(2, Detalhar([NovaSaida("Lava jato", 1m), NovaSaida("Lavajato", 1m)]).Count);

    [Fact]
    public void RN15_DescricaoVazia_ViraSemDescricao()
    {
        Assert.Equal(
            [new ItemDoDetalhamento("Sem descrição", Veiculos, 3m, 1m)],
            Detalhar([NovaSaida("", 1m), NovaSaida("   ", 2m)]));
    }

    [Fact]
    public void RN15_Com16Itens_Mostra14EAgrupa2EmDemaisItens()
    {
        var itens = Detalhar(NovosItens(16));

        Assert.Equal(15, itens.Count);
        Assert.Equal(Enumerable.Range(3, 14).Reverse().Select(i => $"Item {i:00}"), itens.Take(14).Select(i => i.Descricao));
        Assert.All(itens.Take(14), i => Assert.Null(i.ItensAgrupados));
        Assert.Equal(new ItemDoDetalhamento("Demais itens", null, 3m, 3m / 136m, 2), itens[^1]);
        Assert.Equal(136m, itens.Sum(i => i.Valor));
    }

    [Fact]
    public void RN15_Com14Itens_NaoHaDemaisItens()
    {
        var itens = Detalhar(NovosItens(14));

        Assert.Equal(14, itens.Count);
        Assert.DoesNotContain(itens, i => i.ItensAgrupados is not null);
    }

    /// <summary>D-45: com 15 itens vale a mesma regra, e "Demais itens" tem um só.</summary>
    [Fact]
    public void RN15_Com15Itens_DemaisItensAgrupaUm()
    {
        var itens = Detalhar(NovosItens(15));

        Assert.Equal(15, itens.Count);
        Assert.Equal(new ItemDoDetalhamento("Demais itens", null, 1m, 1m / 120m, 1), itens[^1]);
    }

    [Fact]
    public void RN15_DemaisItens_FicaPorUltimo_MesmoSendoOMaiorValor()
    {
        var itens = Detalhar(Enumerable.Range(1, 30).Select(i => NovaSaida($"Item {i:00}", 10m)));

        Assert.Equal(new ItemDoDetalhamento("Demais itens", null, 160m, 160m / 300m, 16), itens[^1]);
    }

    /// <summary>RN-15 e D-45: o corte em 14 só vale sem categoria filtrada; os outros filtros não o desligam.</summary>
    [Fact]
    public void RN15_ComCategoriaFiltrada_MostraTodosOsItens()
    {
        var saidas = NovosItens(16);

        var porCategoria = Detalhar(saidas, new FiltroPainel(CategoriaId: Veiculos));
        var porPessoa = Detalhar(saidas, new FiltroPainel(Responsavel: Pessoa.Ari));

        Assert.Equal(16, porCategoria.Count);
        Assert.DoesNotContain(porCategoria, i => i.ItensAgrupados is not null);
        Assert.Equal(2, porPessoa[^1].ItensAgrupados);
    }

    /// <summary>D-45: no empate, a descrição (sem acento nem maiúscula) e depois a categoria, em qualquer ordem de leitura.</summary>
    [Fact]
    public void RN15_EmpateDeValor_DesempataPorDescricaoECategoria()
    {
        Saida[] saidas =
        [
            NovaSaida("Óleo", 5m),
            NovaSaida("pneu", 5m),
            NovaSaida("Bateria", 5m),
            NovaSaida("Bateria", 5m, Casa),
        ];
        (string, int?)[] esperado = [("Bateria", Casa), ("Bateria", Veiculos), ("Óleo", Veiculos), ("pneu", Veiculos)];

        Assert.Equal(esperado, Detalhar(saidas).Select(i => (i.Descricao, i.CategoriaId)));
        Assert.Equal(esperado, Detalhar(saidas.Reverse()).Select(i => (i.Descricao, i.CategoriaId)));
    }

    [Fact]
    public void RN15_SemSaidas_ListaVazia() => Assert.Empty(Detalhar([]));
}
