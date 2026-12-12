using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

/// <summary>T-32: séries mensais dos 7 gráficos do painel (RF-17, H-12, D-44).</summary>
public class SeriesDoPainelCalculatorTests
{
    private const int Ano = 2027;

    private static readonly Categoria Casa = ComId(Categoria.Criar("Casa"), 1);
    private static readonly Categoria Financiamento = ComId(Categoria.Criar("Financiamento"), 3);
    private static readonly Cofrinho DaAri = ComId(Cofrinho.Criar("Da Ari", TitularCofrinho.Ari, null, 10m, 0m), 1);
    private static readonly Cofrinho Compartilhado =
        ComId(Cofrinho.Criar("Do casal", TitularCofrinho.Compartilhado, null, 20m, 0m), 2);
    private static readonly Cartao CartaoAri = ComId(Cartao.Criar("Cartão Ari", Pessoa.Ari, 10, 17), 7);
    private static readonly Cartao CartaoAsafe = ComId(Cartao.Criar("Cartão Asafe", Pessoa.Asafe, null, null), 8);

    private static T ComId<T>(T entidade, int id)
    {
        typeof(T).GetProperty("Id")!.SetValue(entidade, id);
        return entidade;
    }

    private static DateOnly Dia(int mes, int dia, int ano = Ano) => new(ano, mes, dia);

    private static Saida NoCartaoDaAri(DateOnly data, decimal valor, DateOnly vencimento) => Saida.Criar(
        data, Casa.Id, "Compra", valor, FormaPagamento.Credito, Pessoa.Ari, cartaoId: CartaoAri.Id,
        faturaReferencia: new DateOnly(vencimento.Year, vencimento.Month, 1), faturaVencimento: vencimento);

    /// <summary>12 valores: os informados, por mês, e zero nos demais.</summary>
    private static decimal[] Meses(params (int Mes, decimal Valor)[] valores)
    {
        var meses = new decimal[12];
        foreach (var (mes, valor) in valores)
        {
            meses[mes - 1] = valor;
        }

        return meses;
    }

    private static SeriesDoPainel Calcular(
        IReadOnlyCollection<Saida>? saidas = null,
        IReadOnlyCollection<Entrada>? entradas = null,
        IReadOnlyCollection<DepositoCofrinho>? depositos = null,
        IReadOnlyCollection<Transferencia>? transferencias = null,
        FiltroPainel? filtro = null) =>
        SeriesDoPainelCalculator.Calcular(
            Ano,
            new MovimentosRegistrados(1000m, 500m, entradas ?? [], saidas ?? [], depositos ?? [], transferencias ?? []),
            [DaAri, Compartilhado],
            [Casa, Financiamento],
            [CartaoAri, CartaoAsafe],
            [Financiamento.Id],
            filtro ?? new FiltroPainel());

    [Fact]
    public void RF17_SemLancamentos_TodaSerieTem12Pontos_ESoOsSaldosIniciaisAparecem()
    {
        var series = Calcular();

        var zeros = new decimal[12];
        Assert.Equal(zeros, series.Entradas);
        Assert.Equal(zeros, series.Saidas);
        Assert.Equal(zeros, series.Comprometido);
        Assert.Equal(Enumerable.Repeat(1500m, 12), series.Disponivel);
        Assert.Equal(Enumerable.Repeat(1500m, 12), series.SaldoLivre);
        Assert.Equal(Enumerable.Repeat(30m, 12), series.Reservado);
        Assert.Equal([Casa, Financiamento], series.DespesasPorCategoria.Select(s => s.Item));
        Assert.All(series.DespesasPorCategoria, s => Assert.Equal(zeros, s.Valores));
        Assert.Equal([Pessoa.Ari, Pessoa.Asafe, null], series.GastosPorResponsavel.Select(s => s.Item));
        Assert.All(series.GastosPorResponsavel, s => Assert.Equal(zeros, s.Valores));
        Assert.Equal([CartaoAri, CartaoAsafe], series.FaturasDosCartoes.Select(s => s.Item));
        Assert.All(series.FaturasDosCartoes, s => Assert.Equal(zeros, s.Valores));
        Assert.Equal(zeros, series.TransferenciasAriParaAsafe);
        Assert.Equal(zeros, series.TransferenciasAsafeParaAri);
    }

    /// <summary>RN-08 e D-44: a fatura aparece no mês do vencimento, inclusive a da compra do ano anterior.</summary>
    [Fact]
    public void H12_Faturas_ContamNoMesDoVencimento_ESaidasNoMesDaCompra()
    {
        var series = Calcular(
        [
            NoCartaoDaAri(Dia(12, 20, Ano - 1), 70m, Dia(1, 17)),
            NoCartaoDaAri(Dia(3, 20), 100m, Dia(4, 17)),
            NoCartaoDaAri(Dia(4, 5), 50m, Dia(4, 17)),
            NoCartaoDaAri(Dia(12, 20), 90m, Dia(1, 17, Ano + 1)),
            Saida.Criar(Dia(6, 30), Casa.Id, "Sem dias", 8m, FormaPagamento.Credito, Pessoa.Asafe,
                cartaoId: CartaoAsafe.Id), // sem FaturaVencimento: vale a data da compra (D-10)
        ]);

        Assert.Equal(Meses((1, 70m), (4, 150m)), series.FaturasDosCartoes[0].Valores);
        Assert.Equal(Meses((6, 8m)), series.FaturasDosCartoes[1].Valores);
        Assert.Equal(Meses((3, 100m), (4, 50m), (6, 8m), (12, 90m)), series.Saidas);
        Assert.Equal([248m, 248m, 248m, 98m, 98m, 90m, 90m, 90m, 90m, 90m, 90m, 90m], series.Comprometido);
    }

    /// <summary>RN-01 e RN-20: a soma das séries por responsável é o total, com uma série para "sem responsável".</summary>
    [Fact]
    public void H12_GastosPorResponsavel_SeparaQuemNaoTemResponsavel()
    {
        Saida[] saidas =
        [
            Saida.Criar(Dia(2, 1), Casa.Id, "Mercado", 1m, FormaPagamento.Pix, Pessoa.Ari),
            Saida.Criar(Dia(2, 28), Casa.Id, "Sofá", 2m, FormaPagamento.Cofrinho,
                cofrinhoId: Compartilhado.Id, pessoaCofrinhoCompartilhado: Pessoa.Asafe),
            Saida.Criar(Dia(2, 10), Financiamento.Id, "Moto", 4m, FormaPagamento.ADefinir),
        ];

        var series = Calcular(saidas);
        Assert.Equal(
            [Meses((2, 1m)), Meses((2, 2m)), Meses((2, 4m))],
            series.GastosPorResponsavel.Select(s => s.Valores.ToArray()));

        var soAsafe = Assert.Single(Calcular(saidas, filtro: new FiltroPainel(Pessoa.Asafe)).GastosPorResponsavel);
        Assert.Equal(Pessoa.Asafe, soAsafe.Item);
        Assert.Equal(Meses((2, 2m)), soAsafe.Valores);
    }

    [Fact]
    public void H12_Cofrinhos_AcumulamNoFimDoMes_ESoOsDoTitularComFiltroDePessoa()
    {
        DepositoCofrinho[] depositos = [DepositoCofrinho.Criar(Dia(11, 30), 5m, DaAri.Id, Pessoa.Ari)];

        var series = Calcular(depositos: depositos);
        Assert.Equal([.. Enumerable.Repeat(10m, 10), 15m, 15m], series.Cofrinhos[0].Valores);
        Assert.Equal(Enumerable.Repeat(20m, 12), series.Cofrinhos[1].Valores);
        Assert.Equal([.. Enumerable.Repeat(30m, 10), 35m, 35m], series.Reservado);

        Assert.Equal([DaAri], Calcular(filtro: new FiltroPainel(Pessoa.Ari)).Cofrinhos.Select(s => s.Item));
        Assert.Empty(Calcular(filtro: new FiltroPainel(Pessoa.Asafe)).Cofrinhos);
    }

    /// <summary>RN-05 e D-44: por sentido, só do ano pedido; nenhum filtro muda o gráfico.</summary>
    [Fact]
    public void H12_Transferencias_SomaPorSentidoEMes_ENaoMudaComFiltro()
    {
        Transferencia[] transferencias =
        [
            Transferencia.Criar(Dia(1, 1), 1m, "A", SentidoTransferencia.AriParaAsafe),
            Transferencia.Criar(Dia(1, 31), 2m, "B", SentidoTransferencia.AriParaAsafe),
            Transferencia.Criar(Dia(12, 31), 4m, "C", SentidoTransferencia.AsafeParaAri),
            Transferencia.Criar(Dia(1, 1, Ano + 1), 8m, "D", SentidoTransferencia.AsafeParaAri),
        ];

        foreach (var filtro in new[] { new FiltroPainel(), new FiltroPainel(Pessoa.Ari, 7, 1, FormaPagamento.Pix) })
        {
            var series = Calcular(transferencias: transferencias, filtro: filtro);

            Assert.Equal(Meses((1, 3m)), series.TransferenciasAriParaAsafe);
            Assert.Equal(Meses((12, 4m)), series.TransferenciasAsafeParaAri);
        }
    }

    /// <summary>B-08 e D-44: com o filtro de um item, a lista traz só ele; item inexistente, lista vazia.</summary>
    [Fact]
    public void RF17_FiltroDeItem_DeixaSoOItemNaLista()
    {
        Assert.Equal([Casa], Calcular(filtro: new FiltroPainel(CategoriaId: 1)).DespesasPorCategoria.Select(s => s.Item));
        Assert.Empty(Calcular(filtro: new FiltroPainel(CategoriaId: 99)).DespesasPorCategoria);
        Assert.Equal([CartaoAsafe], Calcular(filtro: new FiltroPainel(CartaoId: 8)).FaturasDosCartoes.Select(s => s.Item));
        Assert.Equal([CartaoAri], Calcular(filtro: new FiltroPainel(Pessoa.Ari)).FaturasDosCartoes.Select(s => s.Item));
        Assert.Empty(Calcular(filtro: new FiltroPainel(Pessoa.Ari, CartaoId: 8)).FaturasDosCartoes);
    }
}
