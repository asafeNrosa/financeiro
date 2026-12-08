using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class SaidaPagaComCofrinhoTests
{
    private static readonly DateOnly DataLimite = new(2027, 6, 30);
    private static readonly DateOnly Dia = new(2027, 3, 10);

    private static decimal SaldoConta(Pessoa pessoa, decimal saldoInicial, IEnumerable<Saida> saidas) =>
        SaldoContaCalculator.Calcular(pessoa, saldoInicial, DataLimite, [], saidas, [], []);

    // ---------- Critério de aceite ----------

    [Fact]
    public void CA02_SaidaDe50PagaComCofrinhoDaAri_Cofrinho100EContaContinua500()
    {
        var cofrinho = Cofrinho.Criar("Ari - Dia a dia", TitularCofrinho.Ari, null, 150m, 0m);
        var saida = Saida.CriarPagaComCofrinho(Dia, 1, "Lanche", 50m, cofrinho);

        var saldoCofrinho = SaldoCofrinhoCalculator.Calcular(cofrinho, [], [saida], DataLimite).Saldo;
        var contaAri = SaldoConta(Pessoa.Ari, 500m, [saida]);

        Assert.Equal(100m, saldoCofrinho);
        Assert.Equal(500m, contaAri);
    }

    // ---------- RN-04: forma Cofrinho exige o cofrinho ----------

    [Fact]
    public void RN04_FormaCofrinhoSemCofrinhoId_EhRecusada()
    {
        var erro = Assert.Throws<DomainException>(() =>
            Saida.Criar(Dia, 1, "Lanche", 50m, FormaPagamento.Cofrinho, Pessoa.Ari));

        Assert.Equal("cofrinhoId", erro.Campo);
    }

    [Fact]
    public void RN04_OutraFormaSemCofrinhoId_EhAceita()
    {
        var saida = Saida.Criar(Dia, 1, "Lanche", 50m, FormaPagamento.Pix, Pessoa.Ari);

        Assert.Null(saida.CofrinhoId);
    }

    [Theory]
    [InlineData(Pessoa.Ari)]
    [InlineData(Pessoa.Asafe)]
    public void RN04_SaidaComCofrinhoCompartilhado_NaoAlteraNenhumaConta(Pessoa pessoa)
    {
        var cofrinho = Cofrinho.Criar("Compartilhado", TitularCofrinho.Compartilhado, null, 300m, 0m);
        var saida = Saida.CriarPagaComCofrinho(Dia, 1, "Mercado", 80m, cofrinho, pessoa);

        Assert.Equal(220m, SaldoCofrinhoCalculator.Calcular(cofrinho, [], [saida], DataLimite).Saldo);
        Assert.Equal(500m, SaldoConta(Pessoa.Ari, 500m, [saida]));
        Assert.Equal(400m, SaldoConta(Pessoa.Asafe, 400m, [saida]));
    }

    // ---------- RN-20 / RF-13: cofrinho compartilhado exige a pessoa ----------

    [Fact]
    public void RN20_CofrinhoCompartilhadoSemPessoa_EhRecusado()
    {
        var cofrinho = Cofrinho.Criar("Compartilhado", TitularCofrinho.Compartilhado, null, 300m, 0m);

        var erro = Assert.Throws<DomainException>(() =>
            Saida.CriarPagaComCofrinho(Dia, 1, "Mercado", 80m, cofrinho));

        Assert.Equal("pessoaCofrinhoCompartilhado", erro.Campo);
    }

    [Theory]
    [InlineData(Pessoa.Ari)]
    [InlineData(Pessoa.Asafe)]
    public void RN20_CofrinhoCompartilhadoComPessoa_ResponsavelEhAPessoaInformada(Pessoa pessoa)
    {
        var cofrinho = Cofrinho.Criar("Compartilhado", TitularCofrinho.Compartilhado, null, 300m, 0m);
        var saida = Saida.CriarPagaComCofrinho(Dia, 1, "Mercado", 80m, cofrinho, pessoa);

        Assert.Equal(pessoa, saida.PessoaCofrinhoCompartilhado);
        Assert.Equal(pessoa, ResponsavelResolver.Resolver(saida, cofrinho));
    }

    [Theory]
    [InlineData(TitularCofrinho.Ari, Pessoa.Ari)]
    [InlineData(TitularCofrinho.Asafe, Pessoa.Asafe)]
    public void RN20_CofrinhoDeTitularUnico_ResponsavelEhOTitular(TitularCofrinho titular, Pessoa esperado)
    {
        var cofrinho = Cofrinho.Criar("Dia a dia", titular, null, 300m, 0m);
        var saida = Saida.CriarPagaComCofrinho(Dia, 1, "Lanche", 50m, cofrinho);

        Assert.Equal(esperado, ResponsavelResolver.Resolver(saida, cofrinho));
    }

    [Fact]
    public void RN01_SaidaSemCofrinho_ResponsavelSegueAFormaDePagamento()
    {
        var pix = Saida.Criar(Dia, 1, "Mercado", 80m, FormaPagamento.Pix, Pessoa.Asafe);
        var aDefinir = Saida.Criar(Dia, 1, "Mercado", 80m, FormaPagamento.ADefinir);

        Assert.Equal(Pessoa.Asafe, ResponsavelResolver.Resolver(pix, null));
        Assert.Null(ResponsavelResolver.Resolver(aDefinir, null));
    }

    [Fact]
    public void T08_SaidaComCofrinho_ResolvidaComOutroCofrinho_EhRecusada()
    {
        var cofrinho = Cofrinho.Criar("Ari - Dia a dia", TitularCofrinho.Ari, null, 150m, 0m);
        var saida = Saida.Criar(Dia, 1, "Lanche", 50m, FormaPagamento.Cofrinho, cofrinhoId: 99);

        Assert.Throws<ArgumentException>(() => ResponsavelResolver.Resolver(saida, cofrinho));
    }
}
