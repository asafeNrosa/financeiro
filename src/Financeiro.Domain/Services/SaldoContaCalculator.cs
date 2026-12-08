using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>
/// RN-02, RN-03 e RN-05: calcula o saldo da conta de uma pessoa até uma data (inclusive),
/// somando movimentos de qualquer ano (D-05). O saldo nunca é gravado (C-09).
/// <para>
/// Saldo = saldo inicial
/// + entradas da pessoa
/// − saídas da pessoa pagas por PIX, Débito, VR ou VT
/// − saídas da pessoa no Crédito com vencimento da fatura até a data limite
///   (sem <see cref="Saida.FaturaVencimento"/>, vale a data da saída: compatibilidade, D-10)
/// − depósitos em cofrinho que saem da conta da pessoa
/// + transferências recebidas − transferências enviadas.
/// </para>
/// Saídas pagas com cofrinho (RN-04), sem responsável (RN-01) ou de outra pessoa não alteram a conta.
/// </summary>
public static class SaldoContaCalculator
{
    public static decimal Calcular(
        Pessoa pessoa,
        decimal saldoInicial,
        DateOnly dataLimite,
        IEnumerable<Entrada> entradas,
        IEnumerable<Saida> saidas,
        IEnumerable<DepositoCofrinho> depositos,
        IEnumerable<Transferencia> transferencias)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        ArgumentNullException.ThrowIfNull(saidas);
        ArgumentNullException.ThrowIfNull(depositos);
        ArgumentNullException.ThrowIfNull(transferencias);

        var totalEntradas = entradas
            .Where(e => e.Pessoa == pessoa && e.Data <= dataLimite)
            .Sum(e => e.Valor);

        var totalSaidas = saidas
            .Where(s => ResponsavelResolver.Resolver(s.FormaPagamento, s.Pessoa) == pessoa
                && DescontaDaContaAte(s, dataLimite))
            .Sum(s => s.Valor);

        var totalDepositos = depositos
            .Where(d => d.ContaOrigem == pessoa && d.Data <= dataLimite)
            .Sum(d => d.Valor);

        var transferenciasAteLimite = transferencias.Where(t => t.Data <= dataLimite).ToList();
        var totalRecebido = transferenciasAteLimite.Where(t => t.Destino == pessoa).Sum(t => t.Valor);
        var totalEnviado = transferenciasAteLimite.Where(t => t.Origem == pessoa).Sum(t => t.Valor);

        return saldoInicial
            + totalEntradas
            - totalSaidas
            - totalDepositos
            + totalRecebido
            - totalEnviado;
    }

    private static bool DescontaDaContaAte(Saida saida, DateOnly dataLimite) => saida.FormaPagamento switch
    {
        FormaPagamento.Pix
            or FormaPagamento.Debito
            or FormaPagamento.Vr
            or FormaPagamento.Vt => saida.Data <= dataLimite,

        FormaPagamento.Credito => (saida.FaturaVencimento ?? saida.Data) <= dataLimite,

        _ => false,
    };
}
