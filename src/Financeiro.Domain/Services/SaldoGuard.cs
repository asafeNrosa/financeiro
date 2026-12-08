using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Services;

/// <summary>
/// Movimentos já registrados (de qualquer ano, D-05) e os saldos iniciais das contas,
/// usados pelo <see cref="SaldoGuard"/> para calcular o saldo da origem de um novo lançamento.
/// </summary>
public sealed record MovimentosRegistrados(
    decimal SaldoInicialContaAri,
    decimal SaldoInicialContaAsafe,
    IReadOnlyCollection<Entrada> Entradas,
    IReadOnlyCollection<Saida> Saidas,
    IReadOnlyCollection<DepositoCofrinho> Depositos,
    IReadOnlyCollection<Transferencia> Transferencias)
{
    public decimal SaldoInicialDaConta(Pessoa pessoa) =>
        pessoa == Pessoa.Ari ? SaldoInicialContaAri : SaldoInicialContaAsafe;
}

/// <summary>
/// RN-19, PA-09 e D-14: recusa saída, depósito em cofrinho e transferência cuja origem ficaria
/// com saldo negativo. O saldo considerado é o acumulado até o último dia do mês do lançamento,
/// já com o novo movimento. Saldo exatamente zero é permitido.
/// <para>
/// Não bloqueia: compra no Crédito (o dinheiro só sai no vencimento da fatura), saída gerada por
/// série (<see cref="Saida.SerieId"/> preenchido) e saída sem responsável (RN-01), que não mexe
/// em nenhuma conta.
/// </para>
/// Serviço puro: não lê relógio nem banco; recebe os movimentos já carregados.
/// </summary>
public static class SaldoGuard
{
    /// <param name="cofrinho">O cofrinho da saída; obrigatório quando a forma é Cofrinho.</param>
    /// <exception cref="RegraDeNegocioException">A origem ficaria com saldo negativo.</exception>
    public static void ValidarSaida(Saida nova, Cofrinho? cofrinho, MovimentosRegistrados movimentos)
    {
        ArgumentNullException.ThrowIfNull(nova);
        ArgumentNullException.ThrowIfNull(movimentos);

        if (nova.SerieId is not null || nova.FormaPagamento == FormaPagamento.Credito)
        {
            return;
        }

        var dataLimite = UltimoDiaDoMes(nova.Data);
        var saidas = movimentos.Saidas.Append(nova);

        if (nova.FormaPagamento == FormaPagamento.Cofrinho)
        {
            ArgumentNullException.ThrowIfNull(cofrinho);
            if (cofrinho.Id != nova.CofrinhoId)
            {
                throw new ArgumentException("O cofrinho informado não é o cofrinho da saída.", nameof(cofrinho));
            }

            var saldoCofrinho = SaldoCofrinhoCalculator.Calcular(cofrinho, movimentos.Depositos, saidas, dataLimite).Saldo;
            if (saldoCofrinho < 0m)
            {
                throw new RegraDeNegocioException(
                    $"Lançamento recusado: o saldo do cofrinho \"{cofrinho.Nome}\" ficaria negativo.");
            }

            return;
        }

        var pessoa = ResponsavelResolver.Resolver(nova.FormaPagamento, nova.Pessoa);
        if (pessoa is null)
        {
            return;
        }

        ValidarConta(pessoa.Value, dataLimite, movimentos, saidas: saidas);
    }

    /// <exception cref="RegraDeNegocioException">A conta de origem ficaria com saldo negativo.</exception>
    public static void ValidarDeposito(DepositoCofrinho novo, MovimentosRegistrados movimentos)
    {
        ArgumentNullException.ThrowIfNull(novo);
        ArgumentNullException.ThrowIfNull(movimentos);

        ValidarConta(novo.ContaOrigem, UltimoDiaDoMes(novo.Data), movimentos,
            depositos: movimentos.Depositos.Append(novo));
    }

    /// <exception cref="RegraDeNegocioException">A conta de quem envia ficaria com saldo negativo.</exception>
    public static void ValidarTransferencia(Transferencia nova, MovimentosRegistrados movimentos)
    {
        ArgumentNullException.ThrowIfNull(nova);
        ArgumentNullException.ThrowIfNull(movimentos);

        ValidarConta(nova.Origem, UltimoDiaDoMes(nova.Data), movimentos,
            transferencias: movimentos.Transferencias.Append(nova));
    }

    private static void ValidarConta(
        Pessoa pessoa,
        DateOnly dataLimite,
        MovimentosRegistrados movimentos,
        IEnumerable<Saida>? saidas = null,
        IEnumerable<DepositoCofrinho>? depositos = null,
        IEnumerable<Transferencia>? transferencias = null)
    {
        var saldo = SaldoContaCalculator.Calcular(
            pessoa,
            movimentos.SaldoInicialDaConta(pessoa),
            dataLimite,
            movimentos.Entradas,
            saidas ?? movimentos.Saidas,
            depositos ?? movimentos.Depositos,
            transferencias ?? movimentos.Transferencias);

        if (saldo < 0m)
        {
            throw new RegraDeNegocioException(
                $"Lançamento recusado: o saldo da conta de {pessoa} ficaria negativo.");
        }
    }

    private static DateOnly UltimoDiaDoMes(DateOnly data) =>
        new(data.Year, data.Month, DateTime.DaysInMonth(data.Year, data.Month));
}
