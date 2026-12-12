using Financeiro.Application.Repositories;
using Financeiro.Domain;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Alertas;

/// <summary>
/// RF-19, D-13 e D-46: lê o "hoje" do <see cref="IClock"/> (C-30), carrega só o que pode alertar e compõe o
/// <see cref="AlertaCalculator"/>, que tem as regras (RN-17, RN-19).
/// </summary>
public sealed class AlertaService(
    IClock clock,
    IConfiguracaoRepository configuracoes,
    ICofrinhoRepository cofrinhos,
    ICartaoRepository cartoes,
    IEntradaRepository entradas,
    ISaidaParaAlertaRepository saidas,
    IDepositoCofrinhoRepository depositos,
    ITransferenciaRepository transferencias,
    IFaturaPagamentoRepository pagamentosDeFatura)
{
    /// <summary>Vencidas, vence em breve e saldo negativo, nesta ordem; em cada grupo, por vencimento (D-46).</summary>
    public async Task<IReadOnlyList<AlertaResponse>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var hoje = clock.Hoje();
        var limite = hoje.AddDays(AlertaCalculator.DiasDeAntecedencia);

        var configuracao = await configuracoes.GetAsync(cancellationToken);
        var movimentos = new MovimentosRegistrados(
            configuracao?.SaldoInicialContaAri ?? 0m,
            configuracao?.SaldoInicialContaAsafe ?? 0m,
            await entradas.ListAsync(null, hoje, null, cancellationToken),
            await saidas.ListParaAlertasAsync(hoje, limite, cancellationToken),
            await depositos.ListAsync(null, hoje, null, null, cancellationToken),
            await transferencias.ListAsync(null, hoje, null, cancellationToken));

        var alertas = AlertaCalculator.Calcular(
            hoje,
            movimentos,
            await cofrinhos.ListAsync(cancellationToken),
            await cartoes.ListAsync(cancellationToken),
            await pagamentosDeFatura.ListAteAsync(limite, cancellationToken));

        return alertas
            .OrderBy(a => Prioridade(a.Tipo))
            .ThenBy(a => a.Vencimento)
            // Desempate: contas antes de faturas e, no saldo negativo, pessoas antes de cofrinhos.
            .ThenBy(a => a.Referencia.SaidaId ?? int.MaxValue)
            .ThenBy(a => a.Referencia.CartaoId)
            .ThenBy(a => a.Referencia.MesReferencia)
            .ThenBy(a => (int?)a.Referencia.Pessoa ?? int.MaxValue)
            .ThenBy(a => a.Referencia.CofrinhoId)
            .Select(AlertaResponse.De)
            .ToList();
    }

    private static int Prioridade(TipoAlerta tipo) => tipo switch
    {
        TipoAlerta.Vencida => 0,
        TipoAlerta.VenceEmBreve => 1,
        _ => 2,
    };
}
