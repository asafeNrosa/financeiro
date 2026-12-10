using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class PainelCalculatorTests
{
    private const int Veiculos = 2;
    private const int Financiamento = 3;
    private const int Renegociacoes = 4;
    private const int Lazer = 9;

    private const int CartaoDaAri = 1;
    private const int CartaoDoAsafe = 2;

    private const int CofrinhoDaAri = 1;
    private const int CofrinhoDoAsafe = 2;
    private const int CofrinhoCompartilhado = 3;

    private static readonly int[] CategoriasDeDivida = [Financiamento, Renegociacoes];

    private static readonly DateOnly FimDeMarco = new(2027, 3, 31);

    private static Painel Calcular(
        DateOnly posicao,
        decimal saldoAri = 0m,
        decimal saldoAsafe = 0m,
        Saida[]? saidas = null,
        Entrada[]? entradas = null,
        Cofrinho[]? cofrinhos = null,
        FiltroPainel? filtro = null) =>
        PainelCalculator.Calcular(
            posicao,
            new MovimentosRegistrados(saldoAri, saldoAsafe, entradas ?? [], saidas ?? [], [], []),
            cofrinhos ?? [],
            CategoriasDeDivida,
            filtro);

    private static T ComId<T>(T entidade, int id)
    {
        typeof(T).GetProperty("Id")!.SetValue(entidade, id);
        return entidade;
    }

    private static Cofrinho[] Cofrinhos() =>
    [
        ComId(Cofrinho.Criar("Ari - Guardado", TitularCofrinho.Ari, null, 150m, 0m), CofrinhoDaAri),
        ComId(Cofrinho.Criar("Asafe - Carro", TitularCofrinho.Asafe, null, 250m, 0m), CofrinhoDoAsafe),
        ComId(Cofrinho.Criar("Casa nova", TitularCofrinho.Compartilhado, null, 100m, 0m), CofrinhoCompartilhado),
    ];

    private static Saida Divida(DateOnly data, decimal valor, int categoriaId = Financiamento) =>
        Saida.Criar(data, categoriaId, "Financiamento moto", valor, FormaPagamento.BoletoDebitoAuto);

    private static Saida CompraNoCredito(
        DateOnly data, decimal valor, Pessoa pessoa, int cartaoId, DateOnly faturaVencimento) =>
        Saida.Criar(
            data, Lazer, "Compra", valor, FormaPagamento.Credito, pessoa,
            cartaoId: cartaoId,
            faturaReferencia: new DateOnly(faturaVencimento.Year, faturaVencimento.Month, 1),
            faturaVencimento: faturaVencimento);

    /// <summary>
    /// Comprometido depois de março: Ari 130 (crédito 80 + dívida paga com o cofrinho
    /// compartilhado 50), Asafe 320 (crédito 120 + renegociação por PIX 200) e 588,56 sem
    /// responsável. Total 1.038,56.
    /// </summary>
    private static Saida[] SaidasDoCasal() =>
    [
        CompraNoCredito(new DateOnly(2027, 3, 20), 80m, Pessoa.Ari, CartaoDaAri, new DateOnly(2027, 4, 17)),
        CompraNoCredito(new DateOnly(2027, 4, 20), 120m, Pessoa.Asafe, CartaoDoAsafe, new DateOnly(2027, 5, 10)),
        Divida(new DateOnly(2027, 4, 10), 588.56m),
        Saida.Criar(new DateOnly(2027, 5, 5), Renegociacoes, "Acordo banco", 200m, FormaPagamento.Pix, Pessoa.Asafe),
        Saida.Criar(
            new DateOnly(2027, 4, 15), Financiamento, "Parcela", 50m, FormaPagamento.Cofrinho,
            cofrinhoId: CofrinhoCompartilhado, pessoaCofrinhoCompartilhado: Pessoa.Ari),
    ];

    // ---------- Critérios de aceite ----------

    [Fact]
    public void CA07_Disponivel2000EComprometido500_SaldoLivreEh1500()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, saidas: [Divida(new DateOnly(2027, 4, 10), 500m)]);

        Assert.Equal(2000m, painel.Disponivel);
        Assert.Equal(500m, painel.Comprometido);
        Assert.Equal(1500m, painel.SaldoLivre);
    }

    [Fact]
    public void CA08_Contas2000ECofrinhos400_PatrimonioTotalEh2400()
    {
        Cofrinho[] cofrinhos =
        [
            ComId(Cofrinho.Criar("Ari - Guardado", TitularCofrinho.Ari, null, 150m, 0m), CofrinhoDaAri),
            ComId(Cofrinho.Criar("Asafe - Carro", TitularCofrinho.Asafe, null, 250m, 0m), CofrinhoDoAsafe),
        ];

        var painel = Calcular(FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, cofrinhos: cofrinhos);

        Assert.Equal(2000m, painel.Disponivel);
        Assert.Equal(400m, painel.Reservado);
        Assert.Equal(2400m, painel.PatrimonioTotal);
    }

    [Fact]
    public void CA08_PatrimonioTotalNaoDescontaDividas()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m,
            saidas: [Divida(new DateOnly(2027, 4, 10), 700m)],
            cofrinhos: Cofrinhos());

        Assert.Equal(700m, painel.Comprometido);
        Assert.Equal(2000m + 500m, painel.PatrimonioTotal);
    }

    // ---------- Casos gerais ----------

    [Fact]
    public void RN09_PainelVazio_TudoZero()
    {
        Assert.Equal(new Painel(0m, 0m, 0m, 0m, 0m), Calcular(FimDeMarco));
    }

    [Fact]
    public void RN13_ComprometidoMaiorQueDisponivel_SaldoLivreNegativo()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 100m, saidas: [Divida(new DateOnly(2027, 4, 10), 588.56m)]);

        Assert.Equal(-488.56m, painel.SaldoLivre);
    }

    [Fact]
    public void RN09_SaldosAcumuladosAteAPosicao_MovimentoPosteriorNaoEntra()
    {
        var saidas = new[]
        {
            Saida.Criar(new DateOnly(2027, 3, 10), Lazer, "Cinema", 200m, FormaPagamento.Pix, Pessoa.Ari),
            Saida.Criar(new DateOnly(2027, 4, 10), Lazer, "Show", 300m, FormaPagamento.Pix, Pessoa.Ari),
        };
        var entradas = new[] { Entrada.Criar(new DateOnly(2027, 3, 5), TipoEntrada.SalarioFixo, 1000m, Pessoa.Asafe) };

        var painel = Calcular(FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, saidas: saidas, entradas: entradas);

        Assert.Equal(1200m - 200m + 800m + 1000m, painel.Disponivel);
        Assert.Equal(0m, painel.Comprometido);
    }

    [Fact]
    public void RN09_PosicaoInicioDoAno_SaldosIniciaisEComprometidoDesdeJaneiro()
    {
        var inicioDoAno = new DateOnly(2026, 12, 31);
        var saidas = new[]
        {
            Divida(new DateOnly(2027, 1, 10), 588.56m),
            Saida.Criar(new DateOnly(2027, 1, 15), Lazer, "Cinema", 50m, FormaPagamento.Pix, Pessoa.Ari),
        };

        var painel = Calcular(inicioDoAno, saldoAri: 1200m, saldoAsafe: 800m, saidas: saidas, cofrinhos: Cofrinhos());

        Assert.Equal(2000m, painel.Disponivel);
        Assert.Equal(500m, painel.Reservado);
        Assert.Equal(588.56m, painel.Comprometido);
    }

    [Fact]
    public void RN11_SemFiltro_ComprometidoSomaTodosOsResponsaveis()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, saidas: SaidasDoCasal(), cofrinhos: Cofrinhos());

        Assert.Equal(2000m, painel.Disponivel);
        Assert.Equal(500m, painel.Reservado);
        Assert.Equal(1038.56m, painel.Comprometido);
        Assert.Equal(2500m, painel.PatrimonioTotal);
        Assert.Equal(961.44m, painel.SaldoLivre);
    }

    // ---------- Filtro por pessoa (RN-01) ----------

    [Fact]
    public void RN01_FiltroAri_ContaCofrinhosEDividasSoDaAri()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, saidas: SaidasDoCasal(), cofrinhos: Cofrinhos(),
            filtro: new FiltroPainel(Responsavel: Pessoa.Ari));

        Assert.Equal(new Painel(1200m, 150m, 130m, 1350m, 1070m), painel);
    }

    [Fact]
    public void RN01_FiltroAsafe_ContaCofrinhosEDividasSoDoAsafe()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, saidas: SaidasDoCasal(), cofrinhos: Cofrinhos(),
            filtro: new FiltroPainel(Responsavel: Pessoa.Asafe));

        Assert.Equal(new Painel(800m, 250m, 320m, 1050m, 480m), painel);
    }

    [Fact]
    public void RN01_FiltroPorPessoa_CofrinhoCompartilhadoEDividaSemResponsavelSoAparecemEmAmbos()
    {
        var saidas = SaidasDoCasal();
        var cofrinhos = Cofrinhos();

        var ari = Calcular(FimDeMarco, saidas: saidas, cofrinhos: cofrinhos, filtro: new(Pessoa.Ari));
        var asafe = Calcular(FimDeMarco, saidas: saidas, cofrinhos: cofrinhos, filtro: new(Pessoa.Asafe));
        var ambos = Calcular(FimDeMarco, saidas: saidas, cofrinhos: cofrinhos);

        Assert.Equal(ambos.Reservado - 100m, ari.Reservado + asafe.Reservado);
        Assert.Equal(ambos.Comprometido - 588.56m, ari.Comprometido + asafe.Comprometido);
    }

    // ---------- Filtro por cartão (RN-16) ----------

    [Fact]
    public void RN16_FiltroPorCartao_ComprometidoSoComAsComprasDoCartao()
    {
        var painel = Calcular(
            FimDeMarco, saldoAri: 1200m, saldoAsafe: 800m, saidas: SaidasDoCasal(), cofrinhos: Cofrinhos(),
            filtro: new FiltroPainel(CartaoId: CartaoDaAri));

        Assert.Equal(80m, painel.Comprometido);
        Assert.Equal(2000m - 80m, painel.SaldoLivre);
    }

    [Fact]
    public void RN16_FiltroPorCartao_NaoMudaDisponivelNemReservado()
    {
        var saidas = SaidasDoCasal();
        var cofrinhos = Cofrinhos();

        var semFiltro = Calcular(FimDeMarco, 1200m, 800m, saidas, cofrinhos: cofrinhos);
        var comCartao = Calcular(FimDeMarco, 1200m, 800m, saidas, cofrinhos: cofrinhos, filtro: new(CartaoId: CartaoDoAsafe));

        Assert.Equal(semFiltro.Disponivel, comCartao.Disponivel);
        Assert.Equal(semFiltro.Reservado, comCartao.Reservado);
        Assert.Equal(semFiltro.PatrimonioTotal, comCartao.PatrimonioTotal);
        Assert.Equal(120m, comCartao.Comprometido);
    }

    [Fact]
    public void RN16_FiltroPorPessoaECartao_CombinaOsDois()
    {
        var saidas = SaidasDoCasal();
        var cofrinhos = Cofrinhos();

        var asafeNoCartaoDaAri = Calcular(
            FimDeMarco, saidas: saidas, cofrinhos: cofrinhos, filtro: new(Pessoa.Asafe, CartaoDaAri));
        var ariNoCartaoDaAri = Calcular(
            FimDeMarco, saidas: saidas, cofrinhos: cofrinhos, filtro: new(Pessoa.Ari, CartaoDaAri));

        Assert.Equal(0m, asafeNoCartaoDaAri.Comprometido);
        Assert.Equal(80m, ariNoCartaoDaAri.Comprometido);
    }

    // ---------- Filtros de categoria e forma de pagamento (RN-16) ----------

    [Fact]
    public void CA14_FiltroDeCategoriaVeiculos_DisponivelEReservadoNaoMudamEComprometidoSoDaCategoria()
    {
        var revisao = Saida.Criar(
            new DateOnly(2027, 3, 25), Veiculos, "Mecânica carro", 612.50m, FormaPagamento.Credito, Pessoa.Asafe,
            cartaoId: CartaoDoAsafe,
            faturaReferencia: new DateOnly(2027, 4, 1),
            faturaVencimento: new DateOnly(2027, 4, 10));
        Saida[] saidas = [.. SaidasDoCasal(), revisao];
        var cofrinhos = Cofrinhos();

        var semFiltro = Calcular(FimDeMarco, 1200m, 800m, saidas, cofrinhos: cofrinhos);
        var veiculos = Calcular(FimDeMarco, 1200m, 800m, saidas, cofrinhos: cofrinhos, filtro: new(CategoriaId: Veiculos));

        Assert.Equal(semFiltro.Disponivel, veiculos.Disponivel);
        Assert.Equal(semFiltro.Reservado, veiculos.Reservado);
        Assert.Equal(semFiltro.PatrimonioTotal, veiculos.PatrimonioTotal);
        Assert.Equal(612.50m, veiculos.Comprometido);
        Assert.Equal(2000m - 612.50m, veiculos.SaldoLivre);
    }

    [Fact]
    public void CA14_FiltroDeCategoriaDeDivida_ComprometidoSoComAsDividasDaCategoria()
    {
        var painel = Calcular(
            FimDeMarco, 1200m, 800m, SaidasDoCasal(), cofrinhos: Cofrinhos(), filtro: new(CategoriaId: Financiamento));

        Assert.Equal(588.56m + 50m, painel.Comprometido);
        Assert.Equal(2000m, painel.Disponivel);
        Assert.Equal(500m, painel.Reservado);
    }

    [Fact]
    public void CA29_FiltroDeFormaBoleto_DisponivelReservadoEPatrimonioNaoMudamEComprometidoSoNoBoleto()
    {
        var saidas = SaidasDoCasal();
        var cofrinhos = Cofrinhos();

        var semFiltro = Calcular(FimDeMarco, 1200m, 800m, saidas, cofrinhos: cofrinhos);
        var boleto = Calcular(
            FimDeMarco, 1200m, 800m, saidas, cofrinhos: cofrinhos,
            filtro: new(FormaPagamento: FormaPagamento.BoletoDebitoAuto));

        Assert.Equal(semFiltro.Disponivel, boleto.Disponivel);
        Assert.Equal(semFiltro.Reservado, boleto.Reservado);
        Assert.Equal(semFiltro.PatrimonioTotal, boleto.PatrimonioTotal);
        Assert.Equal(588.56m, boleto.Comprometido);
        Assert.Equal(2000m - 588.56m, boleto.SaldoLivre);
    }

    [Fact]
    public void CA29_FiltroDeFormaCredito_ComprometidoSoComAsFaturas()
    {
        var painel = Calcular(
            FimDeMarco, saidas: SaidasDoCasal(), cofrinhos: Cofrinhos(),
            filtro: new(FormaPagamento: FormaPagamento.Credito));

        Assert.Equal(80m + 120m, painel.Comprometido);
    }

    [Fact]
    public void RN16_TodosOsFiltrosValemPorIntersecao()
    {
        var saidas = SaidasDoCasal();
        var cofrinhos = Cofrinhos();

        var ariFinanciamento = Calcular(
            FimDeMarco, saidas: saidas, cofrinhos: cofrinhos, filtro: new(Pessoa.Ari, CategoriaId: Financiamento));
        var asafeCredito = Calcular(
            FimDeMarco, saidas: saidas, cofrinhos: cofrinhos,
            filtro: new(Pessoa.Asafe, FormaPagamento: FormaPagamento.Credito));
        var cartaoDaAriEmRenegociacoes = Calcular(
            FimDeMarco, saidas: saidas, cofrinhos: cofrinhos,
            filtro: new(CartaoId: CartaoDaAri, CategoriaId: Renegociacoes));
        var asafeRenegociacaoNoPix = Calcular(
            FimDeMarco, saidas: saidas, cofrinhos: cofrinhos,
            filtro: new(Pessoa.Asafe, CategoriaId: Renegociacoes, FormaPagamento: FormaPagamento.Pix));

        Assert.Equal(50m, ariFinanciamento.Comprometido);
        Assert.Equal(120m, asafeCredito.Comprometido);
        Assert.Equal(0m, cartaoDaAriEmRenegociacoes.Comprometido);
        Assert.Equal(200m, asafeRenegociacaoNoPix.Comprometido);
    }

    // ---------- Argumentos ----------

    [Fact]
    public void RN09_ArgumentosNulos_LancamArgumentNullException()
    {
        var movimentos = new MovimentosRegistrados(0m, 0m, [], [], [], []);

        Assert.Throws<ArgumentNullException>(() =>
            PainelCalculator.Calcular(FimDeMarco, null!, [], CategoriasDeDivida));
        Assert.Throws<ArgumentNullException>(() =>
            PainelCalculator.Calcular(FimDeMarco, movimentos, null!, CategoriasDeDivida));
        Assert.Throws<ArgumentNullException>(() =>
            PainelCalculator.Calcular(FimDeMarco, movimentos, [], null!));
    }
}
