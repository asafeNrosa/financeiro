using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Paineis;

/// <summary>Os 7 indicadores do painel (RF-15, D-42). Nada disso é gravado (C-09).</summary>
public sealed record PainelResponse(
    decimal Disponivel,
    decimal Reservado,
    decimal Comprometido,
    decimal Patrimonio,
    decimal SaldoLivre,
    decimal Entradas,
    decimal Saidas)
{
    public static PainelResponse De(Painel painel, TotaisDoPeriodo totais) => new(
        painel.Disponivel,
        painel.Reservado,
        painel.Comprometido,
        painel.PatrimonioTotal,
        painel.SaldoLivre,
        totais.Entradas,
        totais.Saidas);
}

/// <summary>
/// As séries dos 7 gráficos da H-12 (RF-17, D-44). Cada lista de valores tem 12 pontos, de janeiro a dezembro.
/// Nada disso é gravado (C-09).
/// </summary>
public sealed record SeriesPainelResponse(
    EntradasESaidasResponse EntradasESaidas,
    EvolucaoDoSaldoResponse EvolucaoDoSaldo,
    IReadOnlyList<SerieDaCategoriaResponse> DespesasPorCategoria,
    IReadOnlyList<SerieDoResponsavelResponse> GastosPorResponsavel,
    EvolucaoDosCofrinhosResponse EvolucaoDosCofrinhos,
    IReadOnlyList<SerieDoCartaoResponse> FaturasDosCartoes,
    TransferenciasPorSentidoResponse Transferencias)
{
    public static SeriesPainelResponse De(SeriesDoPainel series) => new(
        new EntradasESaidasResponse(series.Entradas, series.Saidas),
        new EvolucaoDoSaldoResponse(series.Disponivel, series.Comprometido, series.SaldoLivre),
        series.DespesasPorCategoria
            .Select(s => new SerieDaCategoriaResponse(s.Item.Id, s.Item.Nome, s.Valores)).ToList(),
        series.GastosPorResponsavel
            .Select(s => new SerieDoResponsavelResponse(s.Item, s.Valores)).ToList(),
        new EvolucaoDosCofrinhosResponse(
            series.Reservado,
            series.Cofrinhos.Select(s => new SerieDoCofrinhoResponse(s.Item.Id, s.Item.Nome, s.Valores)).ToList()),
        series.FaturasDosCartoes
            .Select(s => new SerieDoCartaoResponse(s.Item.Id, s.Item.Nome, s.Valores)).ToList(),
        new TransferenciasPorSentidoResponse(series.TransferenciasAriParaAsafe, series.TransferenciasAsafeParaAri));
}

public sealed record EntradasESaidasResponse(IReadOnlyList<decimal> Entradas, IReadOnlyList<decimal> Saidas);

public sealed record EvolucaoDoSaldoResponse(
    IReadOnlyList<decimal> Disponivel, IReadOnlyList<decimal> Comprometido, IReadOnlyList<decimal> SaldoLivre);

public sealed record SerieDaCategoriaResponse(int CategoriaId, string Nome, IReadOnlyList<decimal> Valores);

/// <param name="Pessoa">Nula para as saídas sem responsável (RN-01).</param>
/// <param name="Valores">Total de saídas em cada mês.</param>
public sealed record SerieDoResponsavelResponse(Pessoa? Pessoa, IReadOnlyList<decimal> Valores);

public sealed record EvolucaoDosCofrinhosResponse(
    IReadOnlyList<decimal> Reservado, IReadOnlyList<SerieDoCofrinhoResponse> Cofrinhos);

public sealed record SerieDoCofrinhoResponse(int CofrinhoId, string Nome, IReadOnlyList<decimal> Valores);

public sealed record SerieDoCartaoResponse(int CartaoId, string Nome, IReadOnlyList<decimal> Valores);

public sealed record TransferenciasPorSentidoResponse(
    IReadOnlyList<decimal> AriParaAsafe, IReadOnlyList<decimal> AsafeParaAri);

/// <summary>Um item do detalhamento (H-13, RN-15, D-45). Nada disso é gravado (C-09).</summary>
/// <param name="Descricao">Descrição das saídas somadas, ou "Demais itens".</param>
/// <param name="CategoriaId">Nula em "Demais itens".</param>
/// <param name="Categoria">Nome da categoria; nulo em "Demais itens".</param>
/// <param name="Valor">Soma das saídas do item.</param>
/// <param name="Percentual">Fração do total de saídas (0,25 = 25%), sem arredondar.</param>
/// <param name="ItensAgrupados">Quantos itens "Demais itens" soma; nulo nos outros.</param>
public sealed record ItemDoDetalhamentoResponse(
    string Descricao, int? CategoriaId, string? Categoria, decimal Valor, decimal Percentual, int? ItensAgrupados)
{
    public static ItemDoDetalhamentoResponse De(ItemDoDetalhamento item, IReadOnlyDictionary<int, string> categorias) => new(
        item.Descricao,
        item.CategoriaId,
        item.CategoriaId is { } id ? categorias[id] : null,
        item.Valor,
        item.Percentual,
        item.ItensAgrupados);
}
