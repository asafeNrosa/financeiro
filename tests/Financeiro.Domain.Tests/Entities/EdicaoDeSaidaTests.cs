using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>RF-12, B-06 e D-35: editar saída e série, e desativar a série.</summary>
public class EdicaoDeSaidaTests
{
    private static readonly DateOnly Marco10 = new(2027, 3, 10);

    [Fact]
    public void RF12_SaidaEditar_TrocaOsCamposEditaveis_EMantemSerieParcelaSituacaoEOrigem()
    {
        var saida = Saida.Criar(
            Marco10, 1, "Internet", 99.90m, FormaPagamento.Pix, Pessoa.Ari,
            vencimento: Marco10, serieId: 7, numeroParcela: 3, origemImportacao: "planilha:1");
        var novosDados = Saida.Criar(
            new DateOnly(2027, 4, 2), 2, "Internet nova", 120m, FormaPagamento.Credito, Pessoa.Asafe, cartaoId: 5,
            vencimento: new DateOnly(2027, 4, 2),
            faturaReferencia: new DateOnly(2027, 4, 1), faturaVencimento: new DateOnly(2027, 4, 12));

        saida.Editar(novosDados);

        Assert.Equal(new DateOnly(2027, 4, 2), saida.Data);
        Assert.Equal(2, saida.CategoriaId);
        Assert.Equal("Internet nova", saida.Descricao);
        Assert.Equal(120m, saida.Valor);
        Assert.Equal(FormaPagamento.Credito, saida.FormaPagamento);
        Assert.Equal(Pessoa.Asafe, saida.Pessoa);
        Assert.Equal(5, saida.CartaoId);
        Assert.Equal(new DateOnly(2027, 4, 2), saida.Vencimento);
        Assert.Equal(new DateOnly(2027, 4, 1), saida.FaturaReferencia);
        Assert.Equal(new DateOnly(2027, 4, 12), saida.FaturaVencimento);
        Assert.Equal(7, saida.SerieId);
        Assert.Equal(3, saida.NumeroParcela);
        Assert.Equal("planilha:1", saida.OrigemImportacao);
        Assert.Equal(SituacaoConta.Pendente, saida.Situacao);
        Assert.Null(saida.DataPagamento);
    }

    [Fact]
    public void RF12_SaidaEditar_SaindoDoCreditoParaCofrinho_LimpaCartaoEFatura()
    {
        var saida = Saida.Criar(
            Marco10, 1, "Farmácia", 50m, FormaPagamento.Credito, Pessoa.Ari, cartaoId: 5,
            faturaReferencia: new DateOnly(2027, 3, 1), faturaVencimento: Marco10);
        var cofrinho = Cofrinho.Criar("Compartilhado", TitularCofrinho.Compartilhado, null, 0m, 0m);

        saida.Editar(Saida.CriarPagaComCofrinho(Marco10, 1, "Farmácia", 50m, cofrinho, Pessoa.Asafe));

        Assert.Equal(FormaPagamento.Cofrinho, saida.FormaPagamento);
        Assert.Null(saida.Pessoa);
        Assert.Null(saida.CartaoId);
        Assert.Null(saida.FaturaReferencia);
        Assert.Null(saida.FaturaVencimento);
        Assert.Equal(Pessoa.Asafe, saida.PessoaCofrinhoCompartilhado);
    }

    [Fact]
    public void RF12_SerieEditar_TrocaOsDadosDasProximas_EMantemTipoDiaInicioFimParcelasEAtiva()
    {
        var serie = SerieSaida.Criar(
            TipoSerie.Parcelada, "Notebook", 1, 300m, FormaPagamento.Pix, Pessoa.Ari, null, 20,
            new DateOnly(2027, 10, 1), totalParcelas: 12);
        var novosDados = SerieSaida.Criar(
            TipoSerie.Recorrente, "Notebook novo", 2, 250m, FormaPagamento.Credito, Pessoa.Asafe, 5, 3,
            new DateOnly(2030, 1, 1), new DateOnly(2030, 5, 1), 99);

        serie.Editar(novosDados);

        Assert.Equal("Notebook novo", serie.Descricao);
        Assert.Equal(2, serie.CategoriaId);
        Assert.Equal(250m, serie.Valor);
        Assert.Equal(FormaPagamento.Credito, serie.Forma);
        Assert.Equal(Pessoa.Asafe, serie.Pessoa);
        Assert.Equal(5, serie.CartaoId);
        Assert.Equal(TipoSerie.Parcelada, serie.Tipo);
        Assert.Equal(20, serie.DiaVencimento);
        Assert.Equal(new DateOnly(2027, 10, 1), serie.DataInicio);
        Assert.Null(serie.DataFim);
        Assert.Equal(12, serie.TotalParcelas);
        Assert.True(serie.Ativa);
    }

    [Fact]
    public void B06_SerieDesativar_EhIdempotente_ENaoGeraMaisNada_NemNaViradaDeAno()
    {
        var serie = SerieSaida.Criar(
            TipoSerie.Recorrente, "Internet", 1, 99.90m, FormaPagamento.Pix, Pessoa.Ari, null, 10, new DateOnly(2027, 1, 1));

        serie.Desativar();
        serie.Desativar();

        Assert.False(serie.Ativa);
        Assert.Empty(GeradorDeSeries.Gerar(serie, ateAno: 2027));
        Assert.Empty(GeradorDeSeries.Gerar(serie, ateAno: 2028, aPartirDe: new DateOnly(2028, 1, 1)));
    }
}
