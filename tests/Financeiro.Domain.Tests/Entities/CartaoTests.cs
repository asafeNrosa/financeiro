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
    public void T21_CriarCartao_ComDia0Ou32_EhRecusado(int dia)
    {
        var fechamento = Assert.Throws<DomainException>(() => Cartao.Criar("Nubank", Pessoa.Ari, dia, 17));
        var vencimento = Assert.Throws<DomainException>(() => Cartao.Criar("Nubank", Pessoa.Ari, 10, dia));

        Assert.Equal("diaFechamento", fechamento.Campo);
        Assert.Equal("diaVencimento", vencimento.Campo);
    }

    [Fact]
    public void T21_CriarCartao_SemDias_EhAceitoNoModoDeCompatibilidade()
    {
        var cartao = Cartao.Criar("  Inter  ", Pessoa.Asafe, null, null);

        Assert.Equal("Inter", cartao.Nome);
        Assert.Equal(Pessoa.Asafe, cartao.Pessoa);
        Assert.Null(cartao.DiaFechamento);
        Assert.Null(cartao.DiaVencimento);
        Assert.True(cartao.Ativo);
    }

    [Theory]
    [InlineData(10, null, "diaVencimento")]
    [InlineData(null, 17, "diaFechamento")]
    public void T21_CriarCartao_ComSoUmDosDias_EhRecusado(int? fechamento, int? vencimento, string campo)
    {
        var erro = Assert.Throws<DomainException>(() => Cartao.Criar("Nubank", Pessoa.Ari, fechamento, vencimento));

        Assert.Equal(campo, erro.Campo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void T21_CriarCartao_SemNome_EhRecusado(string? nome)
    {
        var erro = Assert.Throws<DomainException>(() => Cartao.Criar(nome, Pessoa.Ari, null, null));

        Assert.Equal("nome", erro.Campo);
        Assert.Equal("O nome do cartão é obrigatório.", erro.Message);
    }

    [Fact]
    public void T21_CriarCartao_ComNomeDe101Caracteres_EhRecusado()
    {
        Assert.Equal("Nubank", Cartao.Criar("Nubank", Pessoa.Ari, null, null).Nome);
        Assert.Equal(100, Cartao.Criar(new string('a', 100), Pessoa.Ari, null, null).Nome.Length);

        var erro = Assert.Throws<DomainException>(() => Cartao.Criar(new string('a', 101), Pessoa.Ari, null, null));

        Assert.Equal("nome", erro.Campo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void T21_CriarCartao_SemDonoOuComPessoaInexistente_EhRecusado(int pessoa)
    {
        var erro = Assert.Throws<DomainException>(() => Cartao.Criar("Nubank", (Pessoa)pessoa, null, null));

        Assert.Equal("pessoa", erro.Campo);
    }

    [Fact]
    public void T21_EditarCartao_TrocaNomePessoaEDias_ESemDiasVoltaParaACompatibilidade()
    {
        var cartao = Cartao.Criar("Nubank", Pessoa.Ari, null, null);

        cartao.Editar(" Nubank Roxinho ", Pessoa.Asafe, 25, 5);

        Assert.Equal("Nubank Roxinho", cartao.Nome);
        Assert.Equal(Pessoa.Asafe, cartao.Pessoa);
        Assert.Equal(25, cartao.DiaFechamento);
        Assert.Equal(5, cartao.DiaVencimento);
        Assert.True(cartao.Ativo);

        cartao.Editar("Nubank Roxinho", Pessoa.Asafe, null, null);

        Assert.Null(cartao.DiaFechamento);
        Assert.Null(cartao.DiaVencimento);
    }

    [Theory]
    [InlineData("", 10, 17, "nome")]
    [InlineData("Outro", 0, 17, "diaFechamento")]
    [InlineData("Outro", 10, 32, "diaVencimento")]
    [InlineData("Outro", 10, null, "diaVencimento")]
    public void T21_EditarCartao_ComCampoInvalido_NaoAlteraNada(string nome, int? fechamento, int? vencimento, string campo)
    {
        var cartao = Cartao.Criar("Nubank", Pessoa.Ari, 10, 17);

        var erro = Assert.Throws<DomainException>(() => cartao.Editar(nome, Pessoa.Asafe, fechamento, vencimento));

        Assert.Equal(campo, erro.Campo);
        Assert.Equal("Nubank", cartao.Nome);
        Assert.Equal(Pessoa.Ari, cartao.Pessoa);
        Assert.Equal(10, cartao.DiaFechamento);
        Assert.Equal(17, cartao.DiaVencimento);
    }

    [Fact]
    public void T21_EditarCartao_ComPessoaInexistente_NaoAlteraNada()
    {
        var cartao = Cartao.Criar("Nubank", Pessoa.Ari, 10, 17);

        var erro = Assert.Throws<DomainException>(() => cartao.Editar("Outro", (Pessoa)9, 1, 2));

        Assert.Equal("pessoa", erro.Campo);
        Assert.Equal("Nubank", cartao.Nome);
        Assert.Equal(10, cartao.DiaFechamento);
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
