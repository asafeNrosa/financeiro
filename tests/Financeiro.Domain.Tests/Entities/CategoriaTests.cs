using Financeiro.Domain.Entities;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>T-18: regras da entidade <see cref="Categoria"/> (RF-01, B-05, D-25).</summary>
public class CategoriaTests
{
    [Fact]
    public void T18_Criar_TiraEspacosDasPontasEComecaAtiva()
    {
        var categoria = Categoria.Criar("  Pets  ");

        Assert.Equal("Pets", categoria.Nome);
        Assert.True(categoria.Ativa);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void T18_Criar_SemNome_EhRecusado(string? nome)
    {
        var erro = Assert.Throws<DomainException>(() => Categoria.Criar(nome));

        Assert.Equal("nome", erro.Campo);
    }

    [Fact]
    public void T18_Criar_NomeComMaisDe100Caracteres_EhRecusado()
    {
        var erro = Assert.Throws<DomainException>(() => Categoria.Criar(new string('a', Categoria.NomeMaxLength + 1)));

        Assert.Equal("nome", erro.Campo);
    }

    [Fact]
    public void T18_Criar_NomeCom100CaracteresMaisEspacos_EhAceito()
    {
        var categoria = Categoria.Criar(" " + new string('a', Categoria.NomeMaxLength) + " ");

        Assert.Equal(Categoria.NomeMaxLength, categoria.Nome.Length);
    }

    [Fact]
    public void T18_Renomear_TrocaONomeSemEspacosDasPontas()
    {
        var categoria = Categoria.Criar("Pets");

        categoria.Renomear(" Animais ");

        Assert.Equal("Animais", categoria.Nome);
    }

    [Fact]
    public void T18_Renomear_ParaNomeVazio_EhRecusadoEMantemONome()
    {
        var categoria = Categoria.Criar("Pets");

        Assert.Throws<DomainException>(() => categoria.Renomear(" "));

        Assert.Equal("Pets", categoria.Nome);
    }

    [Fact]
    public void T18_Desativar_DeixaInativaEPodeRepetir()
    {
        var categoria = Categoria.Criar("Pets");

        categoria.Desativar();
        categoria.Desativar();

        Assert.False(categoria.Ativa);
    }

    /// <summary>B-05 e D-67: reativar mantém o nome; repetir, ou reativar o que já está ativo, não muda nada.</summary>
    [Fact]
    public void T49B_Reativar_VoltaAFicarAtiva_EPodeRepetir()
    {
        var categoria = Categoria.Criar("Pets");
        var nome = categoria.Nome;
        categoria.Desativar();

        categoria.Reativar();
        Assert.True(categoria.Ativa);
        categoria.Reativar();

        Assert.True(categoria.Ativa);
        Assert.Equal(nome, categoria.Nome);
    }

    [Fact]
    public void T18_Renomear_CategoriaDesativada_EhPermitidoEContinuaInativa()
    {
        var categoria = Categoria.Criar("Pets");
        categoria.Desativar();

        categoria.Renomear("Animais");

        Assert.Equal("Animais", categoria.Nome);
        Assert.False(categoria.Ativa);
    }
}
