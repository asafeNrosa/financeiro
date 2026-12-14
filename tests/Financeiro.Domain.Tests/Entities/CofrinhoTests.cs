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

    private static Cofrinho NovoCofrinho() =>
        Cofrinho.Criar("Ari - Guardado", TitularCofrinho.Ari, "Reserva", 50m, 1000m);

    [Fact]
    public void T20_Criar_TiraEspacosDasPontas_EObjetivoVazioViraNulo()
    {
        var cofrinho = Cofrinho.Criar("  Asafe - Carro  ", TitularCofrinho.Asafe, "   ", 0m, 0m);

        Assert.Equal("Asafe - Carro", cofrinho.Nome);
        Assert.Null(cofrinho.Objetivo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void T20_Criar_SemNome_EhRecusado(string? nome)
    {
        var erro = Assert.Throws<DomainException>(() => Cofrinho.Criar(nome, TitularCofrinho.Ari, null, 0m, 0m));

        Assert.Equal("nome", erro.Campo);
    }

    [Fact]
    public void T20_Criar_NomeOuObjetivoLongoDemais_EhRecusado()
    {
        var nome = Assert.Throws<DomainException>(() =>
            Cofrinho.Criar(new string('a', Cofrinho.NomeMaxLength + 1), TitularCofrinho.Ari, null, 0m, 0m));
        var objetivo = Assert.Throws<DomainException>(() =>
            Cofrinho.Criar("Viagem", TitularCofrinho.Ari, new string('a', Cofrinho.ObjetivoMaxLength + 1), 0m, 0m));

        Assert.Equal("nome", nome.Campo);
        Assert.Equal("objetivo", objetivo.Campo);
    }

    [Fact]
    public void T20_Criar_TitularInexistente_EhRecusado()
    {
        var erro = Assert.Throws<DomainException>(() => Cofrinho.Criar("Viagem", (TitularCofrinho)99, null, 0m, 0m));

        Assert.Equal("titular", erro.Campo);
    }

    [Fact]
    public void T20_Editar_TrocaNomeTitularObjetivoEMeta_SemMexerNoSaldoInicial()
    {
        var cofrinho = NovoCofrinho();

        cofrinho.Editar(" Compartilhado 1 ", TitularCofrinho.Compartilhado, " Viagem ", 0m);

        Assert.Equal("Compartilhado 1", cofrinho.Nome);
        Assert.Equal(TitularCofrinho.Compartilhado, cofrinho.Titular);
        Assert.Equal("Viagem", cofrinho.Objetivo);
        Assert.Equal(0m, cofrinho.Meta);
        Assert.Equal(50m, cofrinho.SaldoInicial);
        Assert.True(cofrinho.Ativo);
    }

    [Fact]
    public void T20_Editar_CofrinhoDesativado_EhAceitoEContinuaDesativado()
    {
        var cofrinho = NovoCofrinho();
        cofrinho.Desativar();

        cofrinho.Editar("Cofrinho Nubank", TitularCofrinho.Asafe, null, 200m);

        Assert.Equal("Cofrinho Nubank", cofrinho.Nome);
        Assert.False(cofrinho.Ativo);
    }

    [Theory]
    [InlineData(" ", TitularCofrinho.Ari, 10, "nome")]
    [InlineData("Novo", (TitularCofrinho)0, 10, "titular")]
    [InlineData("Novo", TitularCofrinho.Ari, -0.01, "meta")]
    public void T20_Editar_ComCampoInvalido_EhRecusadoENaoAlteraNada(
        string nome, TitularCofrinho titular, double meta, string campo)
    {
        var cofrinho = NovoCofrinho();

        var erro = Assert.Throws<DomainException>(() => cofrinho.Editar(nome, titular, "Outro", (decimal)meta));

        Assert.Equal(campo, erro.Campo);
        Assert.Equal("Ari - Guardado", cofrinho.Nome);
        Assert.Equal(TitularCofrinho.Ari, cofrinho.Titular);
        Assert.Equal("Reserva", cofrinho.Objetivo);
        Assert.Equal(1000m, cofrinho.Meta);
    }

    [Fact]
    public void T20_Desativar_EhIdempotente()
    {
        var cofrinho = NovoCofrinho();

        cofrinho.Desativar();
        cofrinho.Desativar();

        Assert.False(cofrinho.Ativo);
    }

    /// <summary>B-04 e D-67: reativar mantém o nome e o saldo inicial; repetir, ou reativar o que já está ativo, não muda nada.</summary>
    [Fact]
    public void T49B_Reativar_VoltaAFicarAtivo_EPodeRepetir()
    {
        var cofrinho = NovoCofrinho();
        var nome = cofrinho.Nome;
        var (saldoInicial, meta) = (cofrinho.SaldoInicial, cofrinho.Meta);
        cofrinho.Desativar();

        cofrinho.Reativar();
        Assert.True(cofrinho.Ativo);
        cofrinho.Reativar();

        Assert.True(cofrinho.Ativo);
        Assert.Equal(nome, cofrinho.Nome);
        Assert.Equal((saldoInicial, meta), (cofrinho.SaldoInicial, cofrinho.Meta));
    }

    /// <summary>D-51: só a importação altera o saldo inicial, com as mesmas regras da criação.</summary>
    [Fact]
    public void RF21_InformarSaldoInicial_TrocaSoOSaldo_ERecusaValorInvalido()
    {
        var cofrinho = Cofrinho.Criar("Fictício", TitularCofrinho.Ari, "Viagem", 0m, 500m);

        cofrinho.InformarSaldoInicial(150.25m);

        Assert.Equal((150.25m, 500m, "Viagem"), (cofrinho.SaldoInicial, cofrinho.Meta, cofrinho.Objetivo));
        Assert.Throws<DomainException>(() => cofrinho.InformarSaldoInicial(-1m));
        Assert.Throws<DomainException>(() => cofrinho.InformarSaldoInicial(10.005m));
        Assert.Equal(150.25m, cofrinho.SaldoInicial);
    }
}
