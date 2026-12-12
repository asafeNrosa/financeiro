using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>Filtros do painel que alteram os indicadores (RF-16, RN-16).</summary>
/// <param name="Responsavel">Ari ou Asafe; nulo é "Ambos".</param>
/// <param name="CartaoId">Cartão de crédito; nulo é "todos".</param>
/// <param name="CategoriaId">Categoria; nulo é "todas".</param>
/// <param name="FormaPagamento">Forma de pagamento; nulo é "todas".</param>
public sealed record FiltroPainel(
    Pessoa? Responsavel = null,
    int? CartaoId = null,
    int? CategoriaId = null,
    FormaPagamento? FormaPagamento = null);

/// <summary>Indicadores do painel na posição escolhida (RF-15). Nada é gravado (C-09, D-04).</summary>
/// <param name="Disponivel">RN-09: soma das contas.</param>
/// <param name="Reservado">RN-10: soma dos cofrinhos.</param>
/// <param name="Comprometido">RN-11: dívidas e faturas de meses posteriores (D-22).</param>
/// <param name="PatrimonioTotal">RN-12: Disponível + Reservado, sem descontar dívidas.</param>
/// <param name="SaldoLivre">RN-13: Disponível − Comprometido; pode ser negativo.</param>
public sealed record Painel(
    decimal Disponivel,
    decimal Reservado,
    decimal Comprometido,
    decimal PatrimonioTotal,
    decimal SaldoLivre);

/// <summary>
/// RN-09 a RN-13: monta os indicadores do painel compondo <see cref="SaldoContaCalculator"/>,
/// <see cref="SaldoCofrinhoCalculator"/> e <see cref="ComprometidoCalculator"/>.
/// <list type="bullet">
/// <item>Posição: os saldos são acumulados até a data (inclusive) e o Comprometido conta os meses
/// posteriores a ela. "Início do ano" é 31/12 do ano anterior (D-22).</item>
/// <item>Responsável (RN-01): Disponível só com a conta da pessoa; Reservado só com os cofrinhos
/// de que ela é titular; Comprometido só com saídas de que ela é responsável. Cofrinho
/// Compartilhado e saída sem responsável aparecem apenas em "Ambos".</item>
/// <item>Cartão, categoria e forma de pagamento (RN-16, CA-14, CA-29): só alteram o Comprometido
/// (e, com ele, o Saldo livre). Disponível, Reservado e Patrimônio total não mudam.</item>
/// <item>Todos os filtros valem juntos, por interseção (D-23).</item>
/// </list>
/// Serviço puro: não lê relógio nem banco; posição e dados vêm do chamador (C-30).
/// </summary>
public static class PainelCalculator
{
    /// <param name="posicao">Data da posição dos saldos.</param>
    /// <param name="movimentos">Saldos iniciais e movimentos de qualquer ano.</param>
    /// <param name="cofrinhos">Cofrinhos cadastrados.</param>
    /// <param name="categoriasDeDivida">Ids das categorias Financiamento e Renegociações (D-22).</param>
    /// <param name="filtro">Filtros de responsável e cartão; nulo é sem filtro.</param>
    public static Painel Calcular(
        DateOnly posicao,
        MovimentosRegistrados movimentos,
        IEnumerable<Cofrinho> cofrinhos,
        IEnumerable<int> categoriasDeDivida,
        FiltroPainel? filtro = null)
    {
        ArgumentNullException.ThrowIfNull(movimentos);
        ArgumentNullException.ThrowIfNull(cofrinhos);
        ArgumentNullException.ThrowIfNull(categoriasDeDivida);

        filtro ??= new FiltroPainel();
        var todosOsCofrinhos = cofrinhos.ToList();

        var disponivel = CalcularDisponivel(posicao, movimentos, filtro.Responsavel);
        var reservado = CalcularReservado(posicao, movimentos, todosOsCofrinhos, filtro.Responsavel);
        var comprometido = ComprometidoCalculator.Calcular(
            posicao, FiltrarSaidas(movimentos.Saidas, todosOsCofrinhos, filtro), categoriasDeDivida);

        return new Painel(
            disponivel,
            reservado,
            comprometido,
            PatrimonioTotal: disponivel + reservado,
            SaldoLivre: disponivel - comprometido);
    }

    private static decimal CalcularDisponivel(DateOnly posicao, MovimentosRegistrados movimentos, Pessoa? responsavel) =>
        Pessoas(responsavel).Sum(pessoa => SaldoContaCalculator.Calcular(
            pessoa,
            movimentos.SaldoInicialDaConta(pessoa),
            posicao,
            movimentos.Entradas,
            movimentos.Saidas,
            movimentos.Depositos,
            movimentos.Transferencias));

    private static decimal CalcularReservado(
        DateOnly posicao, MovimentosRegistrados movimentos, IEnumerable<Cofrinho> cofrinhos, Pessoa? responsavel) =>
        FiltrarCofrinhos(cofrinhos, responsavel)
            .Sum(c => SaldoCofrinhoCalculator.Calcular(c, movimentos.Depositos, movimentos.Saidas, posicao).Saldo);

    /// <summary>D-23: os cofrinhos que contam no Reservado; com responsável, só os de que a pessoa é titular.</summary>
    public static IEnumerable<Cofrinho> FiltrarCofrinhos(IEnumerable<Cofrinho> cofrinhos, Pessoa? responsavel)
    {
        ArgumentNullException.ThrowIfNull(cofrinhos);

        return cofrinhos.Where(c => responsavel is null || TitularEh(c.Titular, responsavel.Value));
    }

    /// <summary>
    /// RN-16 e D-43: as saídas que passam por todos os filtros, por interseção. É a base do Comprometido e do
    /// Total de saídas (<see cref="TotaisDoPeriodoCalculator"/>), para os dois usarem o mesmo critério.
    /// </summary>
    public static IEnumerable<Saida> FiltrarSaidas(
        IEnumerable<Saida> saidas, IEnumerable<Cofrinho> cofrinhos, FiltroPainel filtro)
    {
        ArgumentNullException.ThrowIfNull(saidas);
        ArgumentNullException.ThrowIfNull(cofrinhos);
        ArgumentNullException.ThrowIfNull(filtro);

        var filtradas = saidas;

        if (filtro.CartaoId is { } cartaoId)
        {
            filtradas = filtradas.Where(s => s.FormaPagamento == FormaPagamento.Credito && s.CartaoId == cartaoId);
        }

        if (filtro.CategoriaId is { } categoriaId)
        {
            filtradas = filtradas.Where(s => s.CategoriaId == categoriaId);
        }

        if (filtro.FormaPagamento is { } forma)
        {
            filtradas = filtradas.Where(s => s.FormaPagamento == forma);
        }

        if (filtro.Responsavel is { } pessoa)
        {
            var cofrinhosPorId = cofrinhos.ToDictionary(c => c.Id);
            filtradas = filtradas.Where(s => ResponsavelResolver.Resolver(s, CofrinhoDaSaida(s, cofrinhosPorId)) == pessoa);
        }

        return filtradas;
    }

    private static Cofrinho? CofrinhoDaSaida(Saida saida, IReadOnlyDictionary<int, Cofrinho> cofrinhosPorId) =>
        saida.CofrinhoId is { } id && cofrinhosPorId.TryGetValue(id, out var cofrinho) ? cofrinho : null;

    private static IEnumerable<Pessoa> Pessoas(Pessoa? responsavel) =>
        responsavel is { } pessoa ? [pessoa] : Enum.GetValues<Pessoa>();

    private static bool TitularEh(TitularCofrinho titular, Pessoa pessoa) => titular switch
    {
        TitularCofrinho.Ari => pessoa == Pessoa.Ari,
        TitularCofrinho.Asafe => pessoa == Pessoa.Asafe,
        _ => false,
    };
}
