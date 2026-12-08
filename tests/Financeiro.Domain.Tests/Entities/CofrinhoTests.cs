using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

public class CofrinhoTests
{
    [Fact]
    public void T04_Cofrinho_ComSaldoInicialEMetaZero_EhAceito()
    {
        var cofrinho = Cofrinho.Criar("Ari - Guardado", TitularCofrinho.Ari, null, 0m, 0m);

        Assert.Equal(0m, cofrinho.SaldoInicial);
        Assert.Equal(0m, cofrinho.Meta);
        Assert.True(cofrinho.Ativo);
    }

    [Fact]
    public void T04_Cofrinho_ComSaldoInicialNegativo_EhRecusado()
    {
        var erro = Assert.Throws<DomainException>(() =>
            Cofrinho.Criar("Asafe - Carro", TitularCofrinho.Asafe, "Trocar o carro", -0.01m, 1000m));

        Assert.Equal("saldoInicial", erro.Campo);
    }

    [Fact]
    public void T04_Cofrinho_ComMetaNegativa_EhRecusado()
    {
        var erro = Assert.Throws<DomainException>(() =>
            Cofrinho.Criar("Compartilhado", TitularCofrinho.Compartilhado, null, 100m, -1m));

        Assert.Equal("meta", erro.Campo);
    }
}
