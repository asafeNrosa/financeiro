using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

public class CartaoTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    [InlineData(-1)]
    public void T04_Cartao_ComDiaDeFechamentoForaDe1A31_EhRecusado(int dia)
    {
        var erro = Assert.Throws<DomainException>(() => Cartao.Criar("Nubank", Pessoa.Ari, dia, 17));

        Assert.Equal("diaFechamento", erro.Campo);
        Assert.Equal("O dia deve estar entre 1 e 31.", erro.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    [InlineData(-1)]
    public void T04_Cartao_ComDiaDeVencimentoForaDe1A31_EhRecusado(int dia)
    {
        var erro = Assert.Throws<DomainException>(() => Cartao.Criar("Nubank", Pessoa.Ari, 10, dia));

        Assert.Equal("diaVencimento", erro.Campo);
    }

    [Theory]
    [InlineData(1, 31)]
    [InlineData(31, 1)]
    [InlineData(10, 17)]
    public void T04_Cartao_ComDiasEntre1E31_EhAceito(int fechamento, int vencimento)
    {
        var cartao = Cartao.Criar("Nubank", Pessoa.Ari, fechamento, vencimento);

        Assert.Equal(fechamento, cartao.DiaFechamento);
        Assert.Equal(vencimento, cartao.DiaVencimento);
        Assert.True(cartao.Ativo);
    }

    [Fact]
    public void T04_Cartao_SemDias_EhAceito()
    {
        var cartao = Cartao.Criar("Inter", Pessoa.Asafe, null, null);

        Assert.Null(cartao.DiaFechamento);
        Assert.Null(cartao.DiaVencimento);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void T04_SerieSaida_ComDiaDeVencimentoForaDe1A31_EhRecusada(int dia)
    {
        var erro = Assert.Throws<DomainException>(() =>
            SerieSaida.Criar(TipoSerie.Recorrente, "Internet", 1, 99.90m, FormaPagamento.Debito,
                Pessoa.Ari, null, dia, new DateOnly(2027, 1, 1)));

        Assert.Equal("diaVencimento", erro.Campo);
    }
}
