using System.Globalization;
using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Paineis;

/// <summary>
/// RF-15 a RF-17 e D-15: carrega os movimentos e devolve os 7 indicadores do painel (T-30, T-31, D-42, D-43), as
/// séries dos 7 gráficos (T-32, D-44) e o detalhamento por item (T-33, D-45). As contas ficam no Domínio:
/// <see cref="PainelCalculator"/>, <see cref="TotaisDoPeriodoCalculator"/>, <see cref="SeriesDoPainelCalculator"/> e
/// <see cref="DetalhamentoPorItemCalculator"/>.
/// </summary>
public sealed class PainelService(
    IConfiguracaoRepository configuracoes,
    ICofrinhoRepository cofrinhos,
    IEntradaRepository entradas,
    ISaidaRepository saidas,
    IDepositoCofrinhoRepository depositos,
    ITransferenciaRepository transferencias,
    ICategoriaRepository categorias,
    ICartaoRepository cartoes)
{
    public const string PosicaoInicioDoAno = "inicio";

    /// <summary>D-42: o início do ano 1 e o mês seguinte a dezembro de 9999 não existem no calendário.</summary>
    public const int AnoMinimo = 2;
    public const int AnoMaximo = 9998;

    /// <summary>
    /// D-42: <paramref name="ano"/> e <paramref name="mes"/> (nulo = ano inteiro) definem o período dos totais;
    /// <paramref name="posicao"/> (<c>inicio</c> ou o mês, de 1 a 12) define a data dos saldos e do Comprometido e,
    /// sem ela, vale o fim do período. D-43: o <paramref name="filtro"/> vale por interseção (RN-16).
    /// </summary>
    public async Task<PainelResponse> ObterAsync(
        int? ano, int? mes, string? posicao, FiltroPainel filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        Validar(ano, mes, posicao, filtro);

        var (de, ate) = Periodo(ano!.Value, mes);
        var dataDaPosicao = posicao switch
        {
            null => ate,
            PosicaoInicioDoAno => new DateOnly(ano.Value - 1, 12, 31),
            _ => FimDoMes(ano.Value, LerMes(posicao)!.Value),
        };

        var movimentos = await MovimentosAsync(cancellationToken);
        var todosOsCofrinhos = await cofrinhos.ListAsync(cancellationToken);
        var painel = PainelCalculator.Calcular(dataDaPosicao, movimentos, todosOsCofrinhos, Categoria.IdsDeDivida, filtro);
        var totais = TotaisDoPeriodoCalculator.Calcular(
            de, ate, movimentos.Entradas, movimentos.Saidas, todosOsCofrinhos, filtro);

        return PainelResponse.De(painel, totais);
    }

    /// <summary>
    /// RF-17, H-12 e D-44: as séries dos 7 gráficos, com 12 pontos mensais do <paramref name="ano"/>. Os dados são
    /// lidos uma vez só e os meses são calculados em memória (R-07).
    /// </summary>
    public async Task<SeriesPainelResponse> ObterSeriesAsync(
        int? ano, FiltroPainel filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        Validar(ano, null, null, filtro);

        var movimentos = await MovimentosAsync(cancellationToken);
        var series = SeriesDoPainelCalculator.Calcular(
            ano!.Value,
            movimentos,
            await cofrinhos.ListAsync(cancellationToken),
            await categorias.ListAsync(somenteAtivas: false, cancellationToken),
            await cartoes.ListAsync(cancellationToken),
            Categoria.IdsDeDivida,
            filtro);

        return SeriesPainelResponse.De(series);
    }

    /// <summary>
    /// H-13, RN-15 e D-45: as saídas do período somadas por item, com os mesmos parâmetros e filtros do Total de saídas
    /// de <see cref="ObterAsync"/>.
    /// </summary>
    public async Task<IReadOnlyList<ItemDoDetalhamentoResponse>> ObterDetalhamentoAsync(
        int? ano, int? mes, FiltroPainel filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        Validar(ano, mes, null, filtro);

        var (de, ate) = Periodo(ano!.Value, mes);
        var itens = DetalhamentoPorItemCalculator.Calcular(
            de,
            ate,
            await saidas.ListAsync(cancellationToken: cancellationToken),
            await cofrinhos.ListAsync(cancellationToken),
            filtro);
        var nomes = (await categorias.ListAsync(somenteAtivas: false, cancellationToken)).ToDictionary(c => c.Id, c => c.Nome);

        return itens.Select(item => ItemDoDetalhamentoResponse.De(item, nomes)).ToList();
    }

    /// <summary>D-04, D-05 e D-42: movimentos de qualquer data; saldos iniciais zero sem configuração.</summary>
    private async Task<MovimentosRegistrados> MovimentosAsync(CancellationToken cancellationToken)
    {
        var configuracao = await configuracoes.GetAsync(cancellationToken);
        return new MovimentosRegistrados(
            configuracao?.SaldoInicialContaAri ?? 0m,
            configuracao?.SaldoInicialContaAsafe ?? 0m,
            await entradas.ListAsync(null, null, null, cancellationToken),
            await saidas.ListAsync(cancellationToken: cancellationToken),
            await depositos.ListAsync(cancellationToken),
            await transferencias.ListAsync(cancellationToken));
    }

    private static void Validar(int? ano, int? mes, string? posicao, FiltroPainel filtro)
    {
        var erros = new Dictionary<string, string[]>();
        if (ano is null)
        {
            erros["ano"] = ["Informe o ano."];
        }
        else if (ano is < AnoMinimo or > AnoMaximo)
        {
            erros["ano"] = [$"O ano deve estar entre {AnoMinimo} e {AnoMaximo}."];
        }

        if (mes is < 1 or > 12)
        {
            erros["mes"] = ["O mês deve estar entre 1 e 12."];
        }

        if (posicao is not (null or PosicaoInicioDoAno) && LerMes(posicao) is null)
        {
            erros["posicao"] = [$"A posição deve ser \"{PosicaoInicioDoAno}\" (início do ano) ou um mês de 1 a 12 (fim do mês)."];
        }

        if (filtro.Responsavel is { } pessoa && !Enum.IsDefined(pessoa))
        {
            erros["pessoa"] = ["A pessoa deve ser Ari ou Asafe."];
        }

        if (filtro.FormaPagamento is { } forma && !Enum.IsDefined(forma))
        {
            erros["forma"] = ["A forma de pagamento não existe."];
        }

        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }

    private static int? LerMes(string texto) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var mes) && mes is >= 1 and <= 12
            ? mes
            : null;

    /// <summary>D-42: o mês pedido ou, sem ele, o ano inteiro.</summary>
    private static (DateOnly De, DateOnly Ate) Periodo(int ano, int? mes) =>
        (new DateOnly(ano, mes ?? 1, 1), FimDoMes(ano, mes ?? 12));

    private static DateOnly FimDoMes(int ano, int mes) => new(ano, mes, DateTime.DaysInMonth(ano, mes));
}
