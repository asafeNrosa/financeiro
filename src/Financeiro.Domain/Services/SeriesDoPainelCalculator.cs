using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>Série mensal de um item (categoria, pessoa, cofrinho ou cartão): 12 valores, de janeiro a dezembro.</summary>
public sealed record SerieMensal<T>(T Item, IReadOnlyList<decimal> Valores);

/// <summary>As séries dos 7 gráficos da H-12, todas com 12 valores, de janeiro a dezembro (RF-17, D-44).</summary>
public sealed record SeriesDoPainel(
    IReadOnlyList<decimal> Entradas,
    IReadOnlyList<decimal> Saidas,
    IReadOnlyList<decimal> Disponivel,
    IReadOnlyList<decimal> Comprometido,
    IReadOnlyList<decimal> SaldoLivre,
    IReadOnlyList<SerieMensal<Categoria>> DespesasPorCategoria,
    IReadOnlyList<SerieMensal<Pessoa?>> GastosPorResponsavel,
    IReadOnlyList<decimal> Reservado,
    IReadOnlyList<SerieMensal<Cofrinho>> Cofrinhos,
    IReadOnlyList<SerieMensal<Cartao>> FaturasDosCartoes,
    IReadOnlyList<decimal> TransferenciasAriParaAsafe,
    IReadOnlyList<decimal> TransferenciasAsafeParaAri);

/// <summary>
/// RF-17, H-12 e D-44: monta as séries mensais dos gráficos repetindo, mês a mês, os calculadores do painel
/// (<see cref="PainelCalculator"/>, <see cref="TotaisDoPeriodoCalculator"/>, <see cref="ComprometidoCalculator"/> e
/// <see cref="SaldoCofrinhoCalculator"/>), para o gráfico nunca divergir do indicador. Totais são do mês; saldos e
/// Comprometido, da posição no fim do mês (D-42). Os filtros têm o alcance da RN-16 e do D-43.
/// Serviço puro: não lê relógio nem banco (C-30).
/// </summary>
public static class SeriesDoPainelCalculator
{
    public const int MesesDoAno = 12;

    /// <param name="ano">Ano das séries (C-28).</param>
    /// <param name="movimentos">Saldos iniciais e movimentos de qualquer ano (D-05).</param>
    /// <param name="cofrinhos">Todos os cofrinhos cadastrados, inclusive os desativados (D-23).</param>
    /// <param name="categorias">Todas as categorias cadastradas.</param>
    /// <param name="cartoes">Todos os cartões cadastrados.</param>
    /// <param name="categoriasDeDivida">Ids das categorias Financiamento e Renegociações (D-22).</param>
    /// <param name="filtro">Filtros do painel.</param>
    public static SeriesDoPainel Calcular(
        int ano,
        MovimentosRegistrados movimentos,
        IReadOnlyList<Cofrinho> cofrinhos,
        IEnumerable<Categoria> categorias,
        IEnumerable<Cartao> cartoes,
        IReadOnlyList<int> categoriasDeDivida,
        FiltroPainel filtro)
    {
        ArgumentNullException.ThrowIfNull(movimentos);
        ArgumentNullException.ThrowIfNull(cofrinhos);
        ArgumentNullException.ThrowIfNull(categorias);
        ArgumentNullException.ThrowIfNull(cartoes);
        ArgumentNullException.ThrowIfNull(categoriasDeDivida);
        ArgumentNullException.ThrowIfNull(filtro);

        var totais = PorMes(ano, (de, ate) => TotaisDoPeriodoCalculator.Calcular(
            de, ate, movimentos.Entradas, movimentos.Saidas, cofrinhos, filtro));
        var posicoes = PorMes(ano, (_, ate) => PainelCalculator.Calcular(
            ate, movimentos, cofrinhos, categoriasDeDivida, filtro));
        var saidas = totais.Select(t => t.Saidas).ToList();

        // Os itens das listas são os que cabem no filtro; as saídas de cada um passam pelo filtro inteiro (interseção).
        IReadOnlyList<decimal> SaidasCom(FiltroPainel filtroDoItem) =>
            SaidasPorMes(ano, PainelCalculator.FiltrarSaidas(movimentos.Saidas, cofrinhos, filtroDoItem).ToList());

        return new SeriesDoPainel(
            Entradas: totais.Select(t => t.Entradas).ToList(),
            Saidas: saidas,
            Disponivel: posicoes.Select(p => p.Disponivel).ToList(),
            Comprometido: posicoes.Select(p => p.Comprometido).ToList(),
            SaldoLivre: posicoes.Select(p => p.SaldoLivre).ToList(),
            DespesasPorCategoria: categorias
                .Where(c => filtro.CategoriaId is null || c.Id == filtro.CategoriaId)
                .Select(c => new SerieMensal<Categoria>(c, SaidasCom(filtro with { CategoriaId = c.Id })))
                .ToList(),
            GastosPorResponsavel: GastosPorResponsavel(saidas, filtro, SaidasCom),
            Reservado: posicoes.Select(p => p.Reservado).ToList(),
            Cofrinhos: PainelCalculator.FiltrarCofrinhos(cofrinhos, filtro.Responsavel)
                .Select(c => new SerieMensal<Cofrinho>(c, PorMes(ano, (_, ate) =>
                    SaldoCofrinhoCalculator.Calcular(c, movimentos.Depositos, movimentos.Saidas, ate).Saldo)))
                .ToList(),
            FaturasDosCartoes: cartoes
                .Where(c => filtro.CartaoId is null || c.Id == filtro.CartaoId)
                .Where(c => filtro.Responsavel is null || c.Pessoa == filtro.Responsavel)
                .Select(c => new SerieMensal<Cartao>(c, FaturasPorMes(
                    ano,
                    PainelCalculator.FiltrarSaidas(movimentos.Saidas, cofrinhos, filtro with { CartaoId = c.Id }).ToList(),
                    categoriasDeDivida)))
                .ToList(),
            TransferenciasAriParaAsafe: TransferenciasPorMes(ano, movimentos, SentidoTransferencia.AriParaAsafe),
            TransferenciasAsafeParaAri: TransferenciasPorMes(ano, movimentos, SentidoTransferencia.AsafeParaAri));
    }

    /// <summary>RN-01: com pessoa no filtro, só a dela; em "Ambos", também o que ficou sem responsável.</summary>
    private static List<SerieMensal<Pessoa?>> GastosPorResponsavel(
        IReadOnlyList<decimal> totalDeSaidas, FiltroPainel filtro, Func<FiltroPainel, IReadOnlyList<decimal>> saidasCom)
    {
        if (filtro.Responsavel is not null)
        {
            return [new SerieMensal<Pessoa?>(filtro.Responsavel, totalDeSaidas)];
        }

        var series = Enum.GetValues<Pessoa>()
            .Select(p => new SerieMensal<Pessoa?>(p, saidasCom(filtro with { Responsavel = p })))
            .ToList();
        var semResponsavel = totalDeSaidas.Select((total, mes) => total - series.Sum(s => s.Valores[mes])).ToList();

        return [.. series, new SerieMensal<Pessoa?>(null, semResponsavel)];
    }

    private static IReadOnlyList<decimal> SaidasPorMes(int ano, IReadOnlyList<Saida> saidas) =>
        PorMes(ano, (de, ate) => TotaisDoPeriodoCalculator.Calcular(de, ate, [], saidas).Saidas);

    /// <summary>
    /// D-44: a fatura que vence no mês é o que sai do Comprometido do cartão entre o fim do mês anterior e o fim do mês
    /// (RN-08, RN-11, D-22).
    /// </summary>
    private static IReadOnlyList<decimal> FaturasPorMes(
        int ano, IReadOnlyList<Saida> comprasDoCartao, IReadOnlyList<int> categoriasDeDivida) =>
        PorMes(ano, (de, ate) =>
            ComprometidoCalculator.Calcular(de.AddDays(-1), comprasDoCartao, categoriasDeDivida)
            - ComprometidoCalculator.Calcular(ate, comprasDoCartao, categoriasDeDivida));

    private static IReadOnlyList<decimal> TransferenciasPorMes(
        int ano, MovimentosRegistrados movimentos, SentidoTransferencia sentido) =>
        PorMes(ano, (de, ate) => movimentos.Transferencias
            .Where(t => t.Sentido == sentido && t.Data >= de && t.Data <= ate)
            .Sum(t => t.Valor));

    /// <summary>Calcula um valor para cada mês do ano, com o primeiro e o último dia dele.</summary>
    private static IReadOnlyList<T> PorMes<T>(int ano, Func<DateOnly, DateOnly, T> calcular) =>
        Enumerable.Range(1, MesesDoAno)
            .Select(mes => new DateOnly(ano, mes, 1))
            .Select(de => calcular(de, de.AddMonths(1).AddDays(-1)))
            .ToList();
}
