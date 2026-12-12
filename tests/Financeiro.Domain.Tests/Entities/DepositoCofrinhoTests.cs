using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>T-27 e D-38: conta de origem do depósito em cofrinho (RF-10, RF-13, RN-20, PA-07).</summary>
public class DepositoCofrinhoTests
{
    private static readonly DateOnly Dia = new(2027, 3, 10);

    private static Cofrinho NovoCofrinho(TitularCofrinho titular) =>
        Cofrinho.Criar($"Cofrinho {titular}", titular, null, 0m, 0m);

    [Fact]
    public void CA26_DepositoNoCompartilhado_SemContaDeOrigem_EhRecusado()
    {
        var exception = Assert.Throws<DomainException>(() =>
            DepositoCofrinho.CriarNoCofrinho(Dia, 100m, NovoCofrinho(TitularCofrinho.Compartilhado), null));

        Assert.Equal("contaOrigem", exception.Campo);
        Assert.Equal(DepositoCofrinho.ContaOrigemObrigatoriaMessage, exception.Message);
    }

    [Theory]
    [InlineData(Pessoa.Ari)]
    [InlineData(Pessoa.Asafe)]
    public void CA26_DepositoNoCompartilhado_ComContaDeOrigem_SaiDaContaInformada(Pessoa conta)
    {
        var deposito = DepositoCofrinho.CriarNoCofrinho(Dia, 100m, NovoCofrinho(TitularCofrinho.Compartilhado), conta);

        Assert.Equal(conta, deposito.ContaOrigem);
        Assert.Equal(100m, deposito.Valor);
        Assert.Equal(Dia, deposito.Data);
    }

    [Theory]
    [InlineData(TitularCofrinho.Ari, Pessoa.Ari)]
    [InlineData(TitularCofrinho.Asafe, Pessoa.Asafe)]
    public void T27_DepositoNoCofrinhoIndividual_SemContaDeOrigem_SaiDaContaDoTitular(TitularCofrinho titular, Pessoa esperada)
    {
        Assert.Equal(esperada, DepositoCofrinho.CriarNoCofrinho(Dia, 50m, NovoCofrinho(titular), null).ContaOrigem);
        Assert.Equal(esperada, DepositoCofrinho.CriarNoCofrinho(Dia, 50m, NovoCofrinho(titular), esperada).ContaOrigem);
    }

    /// <summary>D-38 (suposição): uma pessoa não deposita no cofrinho individual da outra.</summary>
    [Theory]
    [InlineData(TitularCofrinho.Ari, Pessoa.Asafe)]
    [InlineData(TitularCofrinho.Asafe, Pessoa.Ari)]
    public void T27_DepositoNoCofrinhoIndividualDaOutraPessoa_EhRecusado(TitularCofrinho titular, Pessoa conta)
    {
        var exception = Assert.Throws<DomainException>(() =>
            DepositoCofrinho.CriarNoCofrinho(Dia, 50m, NovoCofrinho(titular), conta));

        Assert.Equal("contaOrigem", exception.Campo);
    }

    [Fact]
    public void T27_ContaDeOrigemForaDoEnum_EhRecusada()
    {
        var exception = Assert.Throws<DomainException>(() =>
            DepositoCofrinho.CriarNoCofrinho(Dia, 50m, NovoCofrinho(TitularCofrinho.Compartilhado), (Pessoa)3));

        Assert.Equal("contaOrigem", exception.Campo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10.005)]
    public void T27_ValorInvalido_EhRecusadoAntesDaContaDeOrigem(double valor)
    {
        var exception = Assert.Throws<DomainException>(() =>
            DepositoCofrinho.CriarNoCofrinho(Dia, (decimal)valor, NovoCofrinho(TitularCofrinho.Compartilhado), null));

        Assert.Equal("valor", exception.Campo);
    }

    [Fact]
    public void RF12_Editar_TrocaDataValorEContaDeOrigem_EMantemOCofrinho()
    {
        var cofrinho = NovoCofrinho(TitularCofrinho.Compartilhado);
        var deposito = DepositoCofrinho.CriarNoCofrinho(Dia, 100m, cofrinho, Pessoa.Ari);
        var novaData = new DateOnly(2027, 4, 2);

        deposito.Editar(DepositoCofrinho.CriarNoCofrinho(novaData, 90m, cofrinho, Pessoa.Asafe));

        Assert.Equal(novaData, deposito.Data);
        Assert.Equal(90m, deposito.Valor);
        Assert.Equal(Pessoa.Asafe, deposito.ContaOrigem);
        Assert.Equal(cofrinho.Id, deposito.CofrinhoId);
    }

    /// <summary>D-39: o cofrinho não muda na edição; para trocar, exclui-se e cria-se outro.</summary>
    [Fact]
    public void RF12_Editar_ComDadosDeOutroCofrinho_EhRecusado_ENadaMuda()
    {
        var deposito = DepositoCofrinho.Criar(Dia, 100m, 1, Pessoa.Ari);
        var deOutroCofrinho = DepositoCofrinho.Criar(Dia, 50m, 2, Pessoa.Ari);

        Assert.Throws<ArgumentException>(() => deposito.Editar(deOutroCofrinho));
        Assert.Equal(100m, deposito.Valor);
        Assert.Equal(1, deposito.CofrinhoId);
    }

    /// <summary>B-10 e D-51: a chave de origem do aporte importado fica mesmo depois da edição.</summary>
    [Fact]
    public void RF21_OrigemImportacao_EhGravada_EAEdicaoNaoMuda()
    {
        var cofrinho = NovoCofrinho(TitularCofrinho.Ari);
        var deposito = DepositoCofrinho.CriarNoCofrinho(Dia, 100m, cofrinho, null, "planilha:1");

        deposito.Editar(DepositoCofrinho.CriarNoCofrinho(Dia, 90m, cofrinho, null));

        Assert.Equal(("planilha:1", 90m), (deposito.OrigemImportacao, deposito.Valor));
    }
}
