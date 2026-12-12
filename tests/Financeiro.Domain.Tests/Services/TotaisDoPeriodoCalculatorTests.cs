using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

/// <summary>T-30: total de entradas e de saídas do período (RF-15, D-42).</summary>
public class TotaisDoPeriodoCalculatorTests
{
    private static readonly DateOnly De = new(2027, 2, 1);
    private static readonly DateOnly Ate = new(2027, 2, 28);

    private static Entrada NovaEntrada(DateOnly data, decimal valor, Pessoa pessoa = Pessoa.Ari) =>
        Entrada.Criar(data, TipoEntrada.SalarioFixo, valor, pessoa);

    private static Saida NovaSaida(DateOnly data, decimal valor) =>
        Saida.Criar(data, 1, "Mercado", valor, FormaPagamento.Pix, Pessoa.Ari);

    [Fact]
    public void RF15_SomaSoOPeriodo_ComAsDuasPontasInclusive()
    {
        var totais = TotaisDoPeriodoCalculator.Calcular(
            De, Ate,
            [
                NovaEntrada(De.AddDays(-1), 1m),
                NovaEntrada(De, 10m),
                NovaEntrada(Ate, 20.50m, Pessoa.Asafe),
                NovaEntrada(Ate.AddDays(1), 1m),
                NovaEntrada(De.AddYears(1), 1m),
            ],
            [
                NovaSaida(De.AddDays(-1), 1m),
                NovaSaida(De, 3m),
                NovaSaida(Ate, 4.25m),
                NovaSaida(Ate.AddDays(1), 1m),
                NovaSaida(De.AddYears(1), 1m),
            ]);

        Assert.Equal(new TotaisDoPeriodo(30.50m, 7.25m), totais);
    }

    [Fact]
    public void RF15_SaidaContaEmQualquerForma_InclusiveCofrinhoESemResponsavel()
    {
        Saida[] saidas =
        [
            NovaSaida(De, 1m),
            Saida.Criar(De, 1, "Conta", 10m, FormaPagamento.BoletoDebitoAuto),
            Saida.Criar(De, 1, "Conta", 100m, FormaPagamento.ADefinir),
            Saida.Criar(De, 1, "Presente", 1000m, FormaPagamento.Cofrinho, cofrinhoId: 1),
        ];

        Assert.Equal(1111m, TotaisDoPeriodoCalculator.Calcular(De, Ate, [], saidas).Saidas);
    }

    [Fact]
    public void RF15_CompraNoCredito_ContaNoMesDaCompra_ENaoNoDoVencimento()
    {
        var compra = Saida.Criar(
            Ate, 1, "Compra", 80m, FormaPagamento.Credito, Pessoa.Ari, cartaoId: 1,
            faturaReferencia: new DateOnly(2027, 3, 1), faturaVencimento: new DateOnly(2027, 3, 17));

        Assert.Equal(80m, TotaisDoPeriodoCalculator.Calcular(De, Ate, [], [compra]).Saidas);
        Assert.Equal(0m, TotaisDoPeriodoCalculator.Calcular(
            new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31), [], [compra]).Saidas);
    }

    /// <summary>RN-16 e D-43: categoria, forma e cartão mudam só as saídas; o responsável muda os dois totais.</summary>
    [Fact]
    public void RN16_EntradasRespondemSoAoResponsavel_ESaidasATodosOsFiltros()
    {
        var compartilhado = Cofrinho.Criar("Casa nova", TitularCofrinho.Compartilhado, null, 0m, 0m);
        typeof(Cofrinho).GetProperty("Id")!.SetValue(compartilhado, 5);
        Entrada[] entradas = [NovaEntrada(De, 10m), NovaEntrada(De, 20m, Pessoa.Asafe)];
        Saida[] saidas =
        [
            NovaSaida(De, 1m), // categoria 1, PIX da Ari
            Saida.Criar(De, 2, "Compra", 2m, FormaPagamento.Credito, Pessoa.Asafe, cartaoId: 7),
            Saida.Criar(De, 2, "Conta", 4m, FormaPagamento.ADefinir), // sem responsável (RN-01)
            Saida.Criar(De, 2, "Sofá", 8m, FormaPagamento.Cofrinho, cofrinhoId: 5,
                pessoaCofrinhoCompartilhado: Pessoa.Ari), // RN-20: da pessoa informada
        ];

        TotaisDoPeriodo Filtrar(FiltroPainel filtro) =>
            TotaisDoPeriodoCalculator.Calcular(De, Ate, entradas, saidas, [compartilhado], filtro);

        Assert.Equal(new TotaisDoPeriodo(30m, 15m), Filtrar(new FiltroPainel()));
        Assert.Equal(new TotaisDoPeriodo(10m, 9m), Filtrar(new FiltroPainel(Responsavel: Pessoa.Ari)));
        Assert.Equal(new TotaisDoPeriodo(20m, 2m), Filtrar(new FiltroPainel(Responsavel: Pessoa.Asafe)));
        Assert.Equal(new TotaisDoPeriodo(30m, 14m), Filtrar(new FiltroPainel(CategoriaId: 2)));
        Assert.Equal(new TotaisDoPeriodo(30m, 4m), Filtrar(new FiltroPainel(FormaPagamento: FormaPagamento.ADefinir)));
        Assert.Equal(new TotaisDoPeriodo(30m, 2m), Filtrar(new FiltroPainel(CartaoId: 7)));
        Assert.Equal(new TotaisDoPeriodo(10m, 8m), Filtrar(new FiltroPainel(Pessoa.Ari, CategoriaId: 2)));
    }

    [Fact]
    public void B08_SemLancamentos_TotaisZerados() =>
        Assert.Equal(new TotaisDoPeriodo(0m, 0m), TotaisDoPeriodoCalculator.Calcular(De, Ate, [], []));
}
