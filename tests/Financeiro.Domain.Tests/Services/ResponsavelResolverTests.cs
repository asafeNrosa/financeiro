using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

public class ResponsavelResolverTests
{
    [Fact]
    public void CA04_PixAsafe_ResponsavelEhAsafe()
    {
        Assert.Equal(Pessoa.Asafe, ResponsavelResolver.Resolver(FormaPagamento.Pix, Pessoa.Asafe));
    }

    [Fact]
    public void CA04_CreditoAri_ResponsavelEhAri()
    {
        Assert.Equal(Pessoa.Ari, ResponsavelResolver.Resolver(FormaPagamento.Credito, Pessoa.Ari));
    }

    [Theory]
    [InlineData(FormaPagamento.Pix, Pessoa.Ari)]
    [InlineData(FormaPagamento.Debito, Pessoa.Ari)]
    [InlineData(FormaPagamento.Debito, Pessoa.Asafe)]
    [InlineData(FormaPagamento.Vr, Pessoa.Ari)]
    [InlineData(FormaPagamento.Vr, Pessoa.Asafe)]
    [InlineData(FormaPagamento.Vt, Pessoa.Ari)]
    [InlineData(FormaPagamento.Vt, Pessoa.Asafe)]
    [InlineData(FormaPagamento.Credito, Pessoa.Asafe)]
    public void CA04_FormaComPessoa_ResponsavelEhAPessoaDaForma(FormaPagamento forma, Pessoa pessoa)
    {
        Assert.Equal(pessoa, ResponsavelResolver.Resolver(forma, pessoa));
    }

    [Fact]
    public void CA04_SaidaADefinir_FicaSemResponsavel()
    {
        Assert.Null(ResponsavelResolver.Resolver(FormaPagamento.ADefinir, null));
    }

    [Theory]
    [InlineData(FormaPagamento.ADefinir)]
    [InlineData(FormaPagamento.BoletoDebitoAuto)]
    [InlineData(FormaPagamento.Dinheiro)]
    public void CA04_FormaSemPessoa_FicaSemResponsavelMesmoComPessoaInformada(FormaPagamento forma)
    {
        Assert.Null(ResponsavelResolver.Resolver(forma, Pessoa.Ari));
        Assert.Null(ResponsavelResolver.Resolver(forma, Pessoa.Asafe));
    }

    [Theory]
    [InlineData(Pessoa.Ari)]
    [InlineData(Pessoa.Asafe)]
    public void T05_Cofrinho_ResponsavelEhAPessoaInformada(Pessoa pessoa)
    {
        Assert.Equal(pessoa, ResponsavelResolver.Resolver(FormaPagamento.Cofrinho, pessoa));
    }

    [Fact]
    public void T05_FormaDesconhecida_EhRecusada()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ResponsavelResolver.Resolver((FormaPagamento)999, Pessoa.Ari));
    }
}
