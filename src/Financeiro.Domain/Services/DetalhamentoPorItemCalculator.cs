using System.Globalization;
using Financeiro.Domain.Entities;

namespace Financeiro.Domain.Services;

/// <summary>Um item do detalhamento: as saídas de mesma descrição e mesma categoria, somadas (RN-15, D-45).</summary>
/// <param name="Descricao">Grafia do lançamento mais recente do item.</param>
/// <param name="CategoriaId">Nula em "Demais itens".</param>
/// <param name="Valor">Soma das saídas do item.</param>
/// <param name="Percentual">Fração do total de saídas do período (1 = 100%), sem arredondar.</param>
/// <param name="ItensAgrupados">Quantos itens "Demais itens" soma; nulo nos outros.</param>
public sealed record ItemDoDetalhamento(
    string Descricao, int? CategoriaId, decimal Valor, decimal Percentual, int? ItensAgrupados = null);

/// <summary>
/// H-13, RN-15 e D-45: detalha por item o Total de saídas do período, do maior valor para o menor. As saídas são as de
/// <see cref="TotaisDoPeriodoCalculator.SaidasDoPeriodo"/>, então a soma dos itens é igual ao total.
/// Serviço puro: não lê relógio nem banco (C-30).
/// </summary>
public static class DetalhamentoPorItemCalculator
{
    /// <summary>RN-15: sem categoria filtrada, os itens além dos 14 maiores viram um só.</summary>
    public const int MaximoDeItens = 14;
    public const string DemaisItens = "Demais itens";
    public const string SemDescricao = "Sem descrição";

    /// <summary>D-45: maiúsculas e acentos não diferenciam descrições, como nos nomes de categoria (D-25).</summary>
    private static readonly StringComparer ComparadorDeDescricao =
        CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    public static IReadOnlyList<ItemDoDetalhamento> Calcular(
        DateOnly de, DateOnly ate, IEnumerable<Saida> saidas, IEnumerable<Cofrinho> cofrinhos, FiltroPainel filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var doPeriodo = TotaisDoPeriodoCalculator.SaidasDoPeriodo(de, ate, saidas, cofrinhos, filtro).ToList();
        var total = doPeriodo.Sum(s => s.Valor);

        var itens = doPeriodo
            .GroupBy(s => s.CategoriaId)
            .SelectMany(categoria => categoria.GroupBy(DescricaoDoItem, ComparadorDeDescricao))
            .Select(saidasDoItem => CriarItem(saidasDoItem.ToList(), total))
            .OrderByDescending(i => i.Valor)
            .ThenBy(i => i.Descricao, ComparadorDeDescricao)
            .ThenBy(i => i.CategoriaId)
            .ToList();

        if (filtro.CategoriaId is not null || itens.Count <= MaximoDeItens)
        {
            return itens;
        }

        var demais = itens.Skip(MaximoDeItens).ToList();
        var valorDosDemais = demais.Sum(i => i.Valor);
        return
        [
            .. itens.Take(MaximoDeItens),
            new ItemDoDetalhamento(DemaisItens, null, valorDosDemais, valorDosDemais / total, demais.Count),
        ];
    }

    private static ItemDoDetalhamento CriarItem(List<Saida> saidas, decimal total)
    {
        var maisRecente = saidas.OrderByDescending(s => s.Data).ThenByDescending(s => s.Id).First();
        var valor = saidas.Sum(s => s.Valor);
        return new ItemDoDetalhamento(DescricaoDoItem(maisRecente), maisRecente.CategoriaId, valor, valor / total);
    }

    private static string DescricaoDoItem(Saida saida) =>
        string.IsNullOrWhiteSpace(saida.Descricao) ? SemDescricao : saida.Descricao.Trim();
}
