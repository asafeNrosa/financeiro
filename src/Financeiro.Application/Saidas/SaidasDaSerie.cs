using Financeiro.Domain.Entities;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Saidas;

/// <summary>
/// D-33, D-34 e D-47: gera as saídas de uma série prontas para gravar, pelo <see cref="GeradorDeSeries"/> e com a fatura
/// das que são no crédito. É o mesmo caminho na criação da série e na virada de ano.
/// </summary>
internal static class SaidasDaSerie
{
    /// <param name="serie">Série já gravada, para as saídas receberem o <c>Id</c> real.</param>
    /// <param name="ateAno">Último ano a gerar, na recorrente.</param>
    /// <param name="aPartirDe">Primeiro mês a gerar; nulo é o início da série.</param>
    /// <param name="cartao">Cartão da série no crédito; nulo nas outras formas.</param>
    /// <param name="cofrinho">Cofrinho da série paga com cofrinho; nulo nas outras formas.</param>
    public static IReadOnlyList<Saida> Gerar(
        SerieSaida serie, int ateAno, DateOnly? aPartirDe, Cartao? cartao, Cofrinho? cofrinho) =>
        GeradorDeSeries.Gerar(serie, ateAno, aPartirDe, cofrinho)
            .Select(gerada => ComFatura(gerada, cartao))
            .ToList();

    /// <summary>
    /// RN-08, D-09 e D-10: na série no crédito, cada saída gerada recebe a fatura calculada para a data dela,
    /// com os dias do cartão no momento do lançamento. Fora do crédito, a saída fica como o gerador a criou.
    /// </summary>
    private static Saida ComFatura(Saida gerada, Cartao? cartao)
    {
        if (cartao is null)
        {
            return gerada;
        }

        var fatura = FaturaCalculator.Calcular(gerada.Data, cartao.DiaFechamento, cartao.DiaVencimento);
        return Saida.Criar(
            gerada.Data,
            gerada.CategoriaId,
            gerada.Descricao,
            gerada.Valor,
            gerada.FormaPagamento,
            pessoa: gerada.Pessoa,
            cartaoId: gerada.CartaoId,
            vencimento: gerada.Vencimento,
            faturaReferencia: fatura.FaturaReferencia,
            faturaVencimento: fatura.FaturaVencimento,
            serieId: gerada.SerieId,
            numeroParcela: gerada.NumeroParcela);
    }
}
