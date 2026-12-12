using System.Globalization;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>
/// O que gerou o alerta, para a tela agir (D-46): a conta fixa (<paramref name="SaidaId"/>), a fatura
/// (<paramref name="CartaoId"/> e <paramref name="MesReferencia"/>), a conta da <paramref name="Pessoa"/> ou o cofrinho
/// (<paramref name="CofrinhoId"/>). Os demais campos são nulos.
/// </summary>
public sealed record ReferenciaDoAlerta(
    int? SaidaId = null,
    int? CartaoId = null,
    DateOnly? MesReferencia = null,
    Pessoa? Pessoa = null,
    int? CofrinhoId = null);

/// <summary>Alerta mostrado ao usuário (RF-19).</summary>
/// <param name="Tipo">Vencida (vermelho), VenceEmBreve (amarelo) ou SaldoNegativo.</param>
/// <param name="Mensagem">Texto em português para o usuário.</param>
/// <param name="Vencimento">Data de vencimento da conta ou da fatura; nulo no saldo negativo.</param>
/// <param name="Referencia">O que gerou o alerta (D-46).</param>
public sealed record Alerta(TipoAlerta Tipo, string Mensagem, DateOnly? Vencimento, ReferenciaDoAlerta Referencia);

/// <summary>
/// RN-17, PA-11 e RN-19: calcula os alertas na data <c>hoje</c>. Nada é gravado (D-13).
/// <list type="bullet">
/// <item>Conta fixa (saída com <see cref="Saida.SerieId"/>) Pendente: vencimento anterior a hoje
/// é Vencida; de hoje até hoje + 3 dias (inclusive) é VenceEmBreve. Conta Paga não alerta.
/// "A definir" também alerta, pois não pode ser paga (B-12). Conta fixa no Crédito não alerta
/// como conta: o alerta vem da fatura.</item>
/// <item>Fatura: saídas no Crédito agrupadas por cartão e <see cref="Saida.FaturaReferencia"/>,
/// vencendo em <see cref="Saida.FaturaVencimento"/>. Sem <see cref="FaturaPagamento"/> para o
/// cartão e o mês, vale a mesma regra. Cartão sem os dois dias cadastrados (compatibilidade,
/// D-10) não gera alerta de fatura.</item>
/// <item>Saldo negativo: conta de cada pessoa e cada cofrinho com saldo acumulado até hoje
/// (inclusive) menor que zero.</item>
/// </list>
/// Serviço puro: não lê relógio nem banco; o "hoje" vem do chamador (C-30).
/// </summary>
public static class AlertaCalculator
{
    /// <summary>PA-11: antecedência do alerta "vence em breve".</summary>
    public const int DiasDeAntecedencia = 3;

    public static IReadOnlyList<Alerta> Calcular(
        DateOnly hoje,
        MovimentosRegistrados movimentos,
        IEnumerable<Cofrinho> cofrinhos,
        IEnumerable<Cartao> cartoes,
        IEnumerable<FaturaPagamento> pagamentosDeFatura)
    {
        ArgumentNullException.ThrowIfNull(movimentos);
        ArgumentNullException.ThrowIfNull(cofrinhos);
        ArgumentNullException.ThrowIfNull(cartoes);
        ArgumentNullException.ThrowIfNull(pagamentosDeFatura);

        return
        [
            .. AlertasDeContasFixas(hoje, movimentos.Saidas),
            .. AlertasDeFaturas(hoje, movimentos.Saidas, cartoes, pagamentosDeFatura),
            .. AlertasDeSaldoNegativo(hoje, movimentos, cofrinhos),
        ];
    }

    private static IEnumerable<Alerta> AlertasDeContasFixas(DateOnly hoje, IEnumerable<Saida> saidas)
    {
        var contasPendentes = saidas
            .Where(s => s.SerieId is not null
                && s.FormaPagamento != FormaPagamento.Credito
                && s.Situacao == SituacaoConta.Pendente
                && s.Vencimento is not null)
            .OrderBy(s => s.Vencimento);

        foreach (var conta in contasPendentes)
        {
            var vencimento = conta.Vencimento!.Value;
            var tipo = Classificar(vencimento, hoje);
            if (tipo is null)
            {
                continue;
            }

            var mensagem = tipo == TipoAlerta.Vencida
                ? $"A conta \"{conta.Descricao}\" venceu em {Formatar(vencimento)} e não foi paga."
                : $"A conta \"{conta.Descricao}\" vence em {Formatar(vencimento)}.";

            yield return new Alerta(tipo.Value, mensagem, vencimento, new ReferenciaDoAlerta(SaidaId: conta.Id));
        }
    }

    private static IEnumerable<Alerta> AlertasDeFaturas(
        DateOnly hoje,
        IEnumerable<Saida> saidas,
        IEnumerable<Cartao> cartoes,
        IEnumerable<FaturaPagamento> pagamentosDeFatura)
    {
        var cartoesComDias = cartoes
            .Where(c => c.DiaFechamento is not null && c.DiaVencimento is not null)
            .ToDictionary(c => c.Id);

        var faturasPagas = pagamentosDeFatura
            .Select(p => (p.CartaoId, p.MesReferencia))
            .ToHashSet();

        var faturas = saidas
            .Where(s => s.FormaPagamento == FormaPagamento.Credito
                && s.CartaoId is not null
                && s.FaturaReferencia is not null
                && s.FaturaVencimento is not null
                && cartoesComDias.ContainsKey(s.CartaoId.Value))
            .GroupBy(s => (CartaoId: s.CartaoId!.Value, Referencia: s.FaturaReferencia!.Value))
            .Where(g => !faturasPagas.Contains((g.Key.CartaoId, g.Key.Referencia)))
            // As compras de uma fatura vencem no mesmo dia (D-09); se o dia do cartão mudou no meio
            // do mês, vale o vencimento mais cedo, para o alerta não chegar atrasado.
            .Select(g => (g.Key.CartaoId, g.Key.Referencia, Vencimento: g.Min(s => s.FaturaVencimento!.Value)))
            .OrderBy(f => f.Vencimento);

        foreach (var fatura in faturas)
        {
            var tipo = Classificar(fatura.Vencimento, hoje);
            if (tipo is null)
            {
                continue;
            }

            var descricao = $"A fatura de {fatura.Referencia.ToString("MM/yyyy", CultureInfo.InvariantCulture)} "
                + $"do cartão \"{cartoesComDias[fatura.CartaoId].Nome}\"";
            var mensagem = tipo == TipoAlerta.Vencida
                ? $"{descricao} venceu em {Formatar(fatura.Vencimento)} e não foi paga."
                : $"{descricao} vence em {Formatar(fatura.Vencimento)}.";

            yield return new Alerta(
                tipo.Value,
                mensagem,
                fatura.Vencimento,
                new ReferenciaDoAlerta(CartaoId: fatura.CartaoId, MesReferencia: fatura.Referencia));
        }
    }

    private static IEnumerable<Alerta> AlertasDeSaldoNegativo(
        DateOnly hoje,
        MovimentosRegistrados movimentos,
        IEnumerable<Cofrinho> cofrinhos)
    {
        foreach (var pessoa in Enum.GetValues<Pessoa>())
        {
            var saldo = SaldoContaCalculator.Calcular(
                pessoa,
                movimentos.SaldoInicialDaConta(pessoa),
                hoje,
                movimentos.Entradas,
                movimentos.Saidas,
                movimentos.Depositos,
                movimentos.Transferencias);

            if (saldo < 0m)
            {
                yield return new Alerta(
                    TipoAlerta.SaldoNegativo,
                    $"O saldo da conta de {pessoa} está negativo.",
                    null,
                    new ReferenciaDoAlerta(Pessoa: pessoa));
            }
        }

        foreach (var cofrinho in cofrinhos)
        {
            var saldo = SaldoCofrinhoCalculator.Calcular(cofrinho, movimentos.Depositos, movimentos.Saidas, hoje).Saldo;

            if (saldo < 0m)
            {
                yield return new Alerta(
                    TipoAlerta.SaldoNegativo,
                    $"O saldo do cofrinho \"{cofrinho.Nome}\" está negativo.",
                    null,
                    new ReferenciaDoAlerta(CofrinhoId: cofrinho.Id));
            }
        }
    }

    /// <summary>RN-17 e PA-11: vencida antes de hoje; vence em breve de hoje até hoje + 3 dias.</summary>
    private static TipoAlerta? Classificar(DateOnly vencimento, DateOnly hoje)
    {
        if (vencimento < hoje)
        {
            return TipoAlerta.Vencida;
        }

        return vencimento <= hoje.AddDays(DiasDeAntecedencia) ? TipoAlerta.VenceEmBreve : null;
    }

    private static string Formatar(DateOnly data) => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
