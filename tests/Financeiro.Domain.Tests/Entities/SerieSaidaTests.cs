using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>D-34, RN-04, RN-20 e RF-13: série paga com cofrinho, no mesmo molde da saída paga com cofrinho.</summary>
public class SerieSaidaTests
{
    private static readonly DateOnly Inicio = new(2027, 1, 1);

    private static Cofrinho CofrinhoCom(TitularCofrinho titular)
    {
        var cofrinho = Cofrinho.Criar("Cofrinho", titular, null, 0m, 0m);
        typeof(Cofrinho).GetProperty(nameof(Cofrinho.Id))!.SetValue(cofrinho, 6);
        return cofrinho;
    }

    [Fact]
    public void T24_Criar_FormaCofrinhoSemCofrinho_LancaDomainException()
    {
        var exception = Assert.Throws<DomainException>(() => SerieSaida.Criar(
            TipoSerie.Recorrente, "Seguro", 1, 150m, FormaPagamento.Cofrinho, null, null, 20, Inicio));

        Assert.Equal("cofrinhoId", exception.Campo);
    }

    [Fact]
    public void T24_CriarPagaComCofrinhoCompartilhado_SemPessoa_LancaDomainException()
    {
        var exception = Assert.Throws<DomainException>(() => SerieSaida.CriarPagaComCofrinho(
            TipoSerie.Parcelada, "Seguro", 1, 150m, CofrinhoCom(TitularCofrinho.Compartilhado), null, 20, Inicio, totalParcelas: 3));

        Assert.Equal("pessoaCofrinhoCompartilhado", exception.Campo);
    }

    [Fact]
    public void T24_CriarPagaComCofrinhoCompartilhado_ComPessoa_GuardaCofrinhoEPessoa()
    {
        var serie = SerieSaida.CriarPagaComCofrinho(
            TipoSerie.Parcelada, "Seguro", 1, 150m, CofrinhoCom(TitularCofrinho.Compartilhado), Pessoa.Ari, 20, Inicio, totalParcelas: 3);

        Assert.Equal(FormaPagamento.Cofrinho, serie.Forma);
        Assert.Equal(6, serie.CofrinhoId);
        Assert.Equal(Pessoa.Ari, serie.PessoaCofrinhoCompartilhado);
        Assert.Null(serie.Pessoa);
        Assert.Null(serie.CartaoId);
        Assert.Equal(3, serie.TotalParcelas);
    }

    [Fact]
    public void T24_CriarPagaComCofrinhoIndividual_SemPessoa_EhAceita()
    {
        var serie = SerieSaida.CriarPagaComCofrinho(
            TipoSerie.Recorrente, "Seguro", 1, 150m, CofrinhoCom(TitularCofrinho.Asafe), null, 20, Inicio);

        Assert.Equal(6, serie.CofrinhoId);
        Assert.Null(serie.PessoaCofrinhoCompartilhado);
    }

    [Fact]
    public void T24_CriarForaDoCofrinho_NaoTemCofrinho()
    {
        var serie = SerieSaida.Criar(TipoSerie.Recorrente, "Internet", 1, 99.90m, FormaPagamento.Pix, Pessoa.Ari, null, 10, Inicio);

        Assert.Null(serie.CofrinhoId);
        Assert.Null(serie.PessoaCofrinhoCompartilhado);
    }
}
