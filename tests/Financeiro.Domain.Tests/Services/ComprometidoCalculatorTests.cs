using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class ComprometidoCalculatorTests
{
    private const int Casa = 1;
    private const int Financiamento = 3;
    private const int Renegociacoes = 4;
    private const int Lazer = 9;

    private const decimal ParcelaDaMoto = 588.56m;

    private static readonly int[] CategoriasDeDivida = [Financiamento, Renegociacoes];

    private static readonly DateOnly FimDeMarco = new(2027, 3, 31);

    private static decimal Comprometido(DateOnly posicao, IEnumerable<Saida> saidas) =>
        ComprometidoCalculator.Calcular(posicao, saidas, CategoriasDeDivida);

    /// <summary>Financiamento da moto: 9 parcelas de R$ 588,56, de janeiro a setembro de 2027.</summary>
    private static IReadOnlyList<Saida> FinanciamentoDaMoto() =>
        Parcelas("Financiamento moto", Financiamento, ParcelaDaMoto, new DateOnly(2027, 1, 10), 9);

    private static IReadOnlyList<Saida> Parcelas(
        string descricao, int categoriaId, decimal valor, DateOnly inicio, int totalParcelas)
    {
        var serie = SerieSaida.Criar(
            TipoSerie.Parcelada,
            descricao,
            categoriaId,
            valor,
            FormaPagamento.BoletoDebitoAuto,
            pessoa: null,
            cartaoId: null,
            diaVencimento: inicio.Day,
            dataInicio: inicio,
            totalParcelas: totalParcelas);

        return GeradorDeSeries.Gerar(serie, inicio.Year);
    }

    private static Saida Avulsa(
        DateOnly data, decimal valor, int categoriaId, FormaPagamento forma = FormaPagamento.Pix) =>
        Saida.Criar(data, categoriaId, "Avulsa", valor, forma, Pessoa.Asafe);

    private static Saida CompraNoCredito(
        DateOnly data, decimal valor, DateOnly? faturaVencimento, int categoriaId = Lazer) =>
        Saida.Criar(
            data, categoriaId, "Compra", valor, FormaPagamento.Credito, Pessoa.Ari,
            cartaoId: 1,
            faturaReferencia: faturaVencimento is { } v ? new DateOnly(v.Year, v.Month, 1) : null,
            faturaVencimento: faturaVencimento);

    // ---------- Critério de aceite ----------

    [Fact]
    public void CA06_MotoDeJaneiroASetembro_PosicaoFimDeMarco_ComprometidoTemAs6ParcelasDeAbrilASetembro()
    {
        Assert.Equal(3531.36m, Comprometido(FimDeMarco, FinanciamentoDaMoto()));
    }

    [Fact]
    public void CA06_PosicaoFimDeMarco_SomaAMotoComAsDemaisDividasDosMesesSeguintes()
    {
        var saidas = FinanciamentoDaMoto()
            .Concat(
            [
                Avulsa(new DateOnly(2027, 5, 20), 250m, Renegociacoes),                 // entra
                CompraNoCredito(new DateOnly(2027, 3, 20), 80m, new DateOnly(2027, 4, 17)), // entra
                Avulsa(new DateOnly(2027, 3, 15), 999m, Renegociacoes),                 // mês da posição
                CompraNoCredito(new DateOnly(2027, 2, 20), 70m, new DateOnly(2027, 3, 17)), // fatura de março
                Avulsa(new DateOnly(2027, 4, 5), 300m, Casa),                            // não é dívida
            ]);

        Assert.Equal(3531.36m + 250m + 80m, Comprometido(FimDeMarco, saidas));
    }

    // ---------- Posição em relação à série ----------

    [Fact]
    public void RN11_PosicaoNoUltimoMesDaSerie_ComprometidoEhZero()
    {
        Assert.Equal(0m, Comprometido(new DateOnly(2027, 9, 30), FinanciamentoDaMoto()));
    }

    [Fact]
    public void RN11_PosicaoAntesDoPrimeiroMes_TodasAsParcelasEntram()
    {
        var inicioDoAno = new DateOnly(2026, 12, 31);

        Assert.Equal(9 * ParcelaDaMoto, Comprometido(inicioDoAno, FinanciamentoDaMoto()));
    }

    [Fact]
    public void RN11_ParcelaDoProprioMesDaPosicao_NaoEntra()
    {
        var parcelaNoFimDoMes = Avulsa(new DateOnly(2027, 3, 31), 100m, Financiamento);
        var posicaoNoMeioDoMes = new DateOnly(2027, 3, 1);

        Assert.Equal(0m, Comprometido(posicaoNoMeioDoMes, [parcelaNoFimDoMes]));
    }

    [Fact]
    public void RN11_ParcelaNoPrimeiroDiaDoMesSeguinte_Entra()
    {
        var parcela = Avulsa(new DateOnly(2027, 4, 1), 100m, Financiamento);

        Assert.Equal(100m, Comprometido(FimDeMarco, [parcela]));
    }

    [Fact]
    public void RN11_SerieSemParcelasFuturas_ComprometidoEhZero()
    {
        var quitada = Parcelas("Renegociação banco", Renegociacoes, 150m, new DateOnly(2027, 1, 5), 2);

        Assert.Equal(0m, Comprometido(FimDeMarco, quitada));
    }

    [Fact]
    public void RN11_SemSaidas_ComprometidoEhZero()
    {
        Assert.Equal(0m, Comprometido(FimDeMarco, []));
    }

    // ---------- Anos seguintes (RN-11, B-02, C-28) ----------

    [Fact]
    public void RN11_ParcelasQueContinuamNoAnoSeguinte_Entram()
    {
        // 12 parcelas de outubro de 2027 a setembro de 2028; posição fim de dezembro de 2027.
        var parcelas = Parcelas("Mecânica", Financiamento, 300m, new DateOnly(2027, 10, 5), 12);

        Assert.Equal(9 * 300m, Comprometido(new DateOnly(2027, 12, 31), parcelas));
    }

    [Fact]
    public void RN11_FuncionaEmQualquerAno()
    {
        var parcelas = Parcelas("Financiamento", Financiamento, 588.56m, new DateOnly(2031, 1, 10), 9);

        Assert.Equal(3531.36m, Comprometido(new DateOnly(2031, 3, 31), parcelas));
    }

    [Fact]
    public void RN11_SaidaDeAnoAnteriorNoMesmoMes_NaoEntra()
    {
        var abrilDoAnoAnterior = Avulsa(new DateOnly(2026, 4, 10), 100m, Financiamento);

        Assert.Equal(0m, Comprometido(FimDeMarco, [abrilDoAnoAnterior]));
    }

    // ---------- Categorias e faturas ----------

    [Fact]
    public void RN11_RenegociacoesEntram()
    {
        var renegociacao = Avulsa(new DateOnly(2027, 6, 10), 412.34m, Renegociacoes);

        Assert.Equal(412.34m, Comprometido(FimDeMarco, [renegociacao]));
    }

    [Fact]
    public void RN11_OutraCategoriaForaDoCredito_NaoEntra()
    {
        var saidas = new[]
        {
            Avulsa(new DateOnly(2027, 4, 10), 100m, Casa),
            Avulsa(new DateOnly(2027, 4, 10), 100m, Lazer, FormaPagamento.Debito),
        };

        Assert.Equal(0m, Comprometido(FimDeMarco, saidas));
    }

    [Fact]
    public void RN11_FaturaComVencimentoEmMesPosterior_EntraMesmoComCompraNoMesDaPosicao()
    {
        var compra = CompraNoCredito(new DateOnly(2027, 3, 25), 80m, new DateOnly(2027, 4, 5));

        Assert.Equal(80m, Comprometido(FimDeMarco, [compra]));
    }

    [Fact]
    public void RN11_FaturaComVencimentoNoMesDaPosicao_NaoEntra()
    {
        var compra = CompraNoCredito(new DateOnly(2027, 2, 25), 80m, new DateOnly(2027, 3, 5));

        Assert.Equal(0m, Comprometido(FimDeMarco, [compra]));
    }

    [Fact]
    public void RN11_CartaoSemDias_FaturaUsaADataDaCompra()
    {
        var compraEmAbril = CompraNoCredito(new DateOnly(2027, 4, 2), 45.90m, faturaVencimento: null);
        var compraEmMarco = CompraNoCredito(new DateOnly(2027, 3, 30), 60m, faturaVencimento: null);

        Assert.Equal(45.90m, Comprometido(FimDeMarco, [compraEmAbril, compraEmMarco]));
    }

    [Fact]
    public void RN11_DividaPagaNoCredito_ContaUmaVezPeloVencimentoDaFatura()
    {
        var dividaNoCredito = CompraNoCredito(
            new DateOnly(2027, 3, 28), 200m, new DateOnly(2027, 4, 10), Financiamento);

        Assert.Equal(200m, Comprometido(FimDeMarco, [dividaNoCredito]));
    }

    [Fact]
    public void RN11_CentavosSaoPreservados()
    {
        var saidas = new[]
        {
            Avulsa(new DateOnly(2027, 4, 10), 0.01m, Financiamento),
            Avulsa(new DateOnly(2027, 5, 10), 0.02m, Renegociacoes),
            CompraNoCredito(new DateOnly(2027, 4, 1), 0.07m, new DateOnly(2027, 4, 17)),
        };

        Assert.Equal(0.10m, Comprometido(FimDeMarco, saidas));
    }

    [Fact]
    public void RN11_ArgumentosNulos_LancamArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ComprometidoCalculator.Calcular(FimDeMarco, null!, CategoriasDeDivida));
        Assert.Throws<ArgumentNullException>(() =>
            ComprometidoCalculator.Calcular(FimDeMarco, [], null!));
    }
}
