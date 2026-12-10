using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>T-22: entrada lançada à mão (RF-09, RN-14, PA-06, D-30).</summary>
public class EntradaTests
{
    private static readonly DateOnly Dia = new(2027, 3, 5);

    [Fact]
    public void T22_CriarEntrada_GuardaOsCamposESemEspacosNaDescricao()
    {
        var entrada = Entrada.Criar(Dia, TipoEntrada.Vr, 800m, Pessoa.Ari, "  VR de março  ");

        Assert.Equal(Dia, entrada.Data);
        Assert.Equal(TipoEntrada.Vr, entrada.Tipo);
        Assert.Equal(800m, entrada.Valor);
        Assert.Equal(Pessoa.Ari, entrada.Pessoa);
        Assert.Equal("VR de março", entrada.Descricao);
        Assert.Null(entrada.OrigemImportacao);
    }

    [Theory]
    [InlineData(TipoEntrada.SalarioFixo)]
    [InlineData(TipoEntrada.Comissao)]
    [InlineData(TipoEntrada.Vale)]
    [InlineData(TipoEntrada.Vr)]
    [InlineData(TipoEntrada.Vt)]
    [InlineData(TipoEntrada.PrimeiraParcela13)]
    [InlineData(TipoEntrada.SegundaParcela13)]
    [InlineData(TipoEntrada.Outros)]
    public void T22_CriarEntrada_ComOs8TiposDaRF09_EhAceita(TipoEntrada tipo) =>
        Assert.Equal(tipo, Entrada.Criar(Dia, tipo, 10m, Pessoa.Asafe).Tipo);

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void T22_CriarEntrada_ComTipoInexistente_EhRecusada(int tipo)
    {
        var erro = Assert.Throws<DomainException>(() => Entrada.Criar(Dia, (TipoEntrada)tipo, 10m, Pessoa.Asafe));

        Assert.Equal("tipo", erro.Campo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void T22_CriarEntrada_SemPessoaValida_EhRecusada(int pessoa)
    {
        var erro = Assert.Throws<DomainException>(() => Entrada.Criar(Dia, TipoEntrada.Vt, 10m, (Pessoa)pessoa));

        Assert.Equal("pessoa", erro.Campo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void T22_CriarEntrada_ComValorZeroOuNegativo_EhRecusada(int valor)
    {
        var erro = Assert.Throws<DomainException>(() => Entrada.Criar(Dia, TipoEntrada.Outros, valor, Pessoa.Ari));

        Assert.Equal("valor", erro.Campo);
        Assert.Equal("O valor deve ser maior que zero.", erro.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void T22_CriarEntrada_SemDescricao_GuardaNulo(string? descricao) =>
        Assert.Null(Entrada.Criar(Dia, TipoEntrada.Outros, 10m, Pessoa.Ari, descricao).Descricao);

    [Fact]
    public void T22_CriarEntrada_ComDescricaoDe201Caracteres_EhRecusada()
    {
        Assert.Equal(200, Entrada.Criar(Dia, TipoEntrada.Outros, 10m, Pessoa.Ari, new string('a', 200)).Descricao!.Length);

        var erro = Assert.Throws<DomainException>(() =>
            Entrada.Criar(Dia, TipoEntrada.Outros, 10m, Pessoa.Ari, new string('a', 201)));

        Assert.Equal("descricao", erro.Campo);
    }

    [Fact]
    public void T22_EditarEntrada_TrocaTodosOsCampos_EMantemAOrigemDaImportacao()
    {
        var entrada = Entrada.Criar(Dia, TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari, "Salário", "planilha:Entradas:2");

        entrada.Editar(new DateOnly(2028, 1, 10), TipoEntrada.Comissao, 450.75m, Pessoa.Asafe, " Comissão ");

        Assert.Equal(new DateOnly(2028, 1, 10), entrada.Data);
        Assert.Equal(TipoEntrada.Comissao, entrada.Tipo);
        Assert.Equal(450.75m, entrada.Valor);
        Assert.Equal(Pessoa.Asafe, entrada.Pessoa);
        Assert.Equal("Comissão", entrada.Descricao);
        Assert.Equal("planilha:Entradas:2", entrada.OrigemImportacao);
    }

    public static TheoryData<TipoEntrada, decimal, Pessoa, string?, string> EdicoesInvalidas => new()
    {
        { (TipoEntrada)99, 10m, Pessoa.Asafe, null, "tipo" },
        { TipoEntrada.Outros, 0m, Pessoa.Asafe, null, "valor" },
        { TipoEntrada.Outros, -1m, Pessoa.Asafe, null, "valor" },
        { TipoEntrada.Outros, 10m, (Pessoa)7, null, "pessoa" },
        { TipoEntrada.Outros, 10m, Pessoa.Asafe, new string('a', 201), "descricao" },
    };

    [Theory]
    [MemberData(nameof(EdicoesInvalidas))]
    public void T22_EditarEntrada_ComCampoInvalido_NaoAlteraNada(
        TipoEntrada tipo, decimal valor, Pessoa pessoa, string? descricao, string campo)
    {
        var entrada = Entrada.Criar(Dia, TipoEntrada.SalarioFixo, 3000m, Pessoa.Ari, "Salário");

        var erro = Assert.Throws<DomainException>(() => entrada.Editar(new DateOnly(2027, 4, 1), tipo, valor, pessoa, descricao));

        Assert.Equal(campo, erro.Campo);
        Assert.Equal(Dia, entrada.Data);
        Assert.Equal(TipoEntrada.SalarioFixo, entrada.Tipo);
        Assert.Equal(3000m, entrada.Valor);
        Assert.Equal(Pessoa.Ari, entrada.Pessoa);
        Assert.Equal("Salário", entrada.Descricao);
    }
}
