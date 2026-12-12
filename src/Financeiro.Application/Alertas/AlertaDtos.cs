using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Alertas;

/// <summary>Alerta devolvido pela API (RF-19, D-46). Nada disso é gravado (C-09, D-13).</summary>
/// <param name="Tipo"><c>vencida</c> (vermelho), <c>vence-em-breve</c> (amarelo) ou <c>saldo-negativo</c>.</param>
/// <param name="Mensagem">Texto em português para o usuário.</param>
/// <param name="Vencimento">Vencimento da conta ou da fatura; nulo no saldo negativo.</param>
/// <param name="SaidaId">A conta fixa a pagar (D-36).</param>
/// <param name="CartaoId">O cartão da fatura a pagar (D-41).</param>
/// <param name="MesReferencia">O mês de referência da fatura, no dia 1 (D-41).</param>
/// <param name="Pessoa">De quem é a conta com saldo negativo.</param>
/// <param name="CofrinhoId">O cofrinho com saldo negativo.</param>
public sealed record AlertaResponse(
    string Tipo,
    string Mensagem,
    DateOnly? Vencimento,
    int? SaidaId,
    int? CartaoId,
    DateOnly? MesReferencia,
    Pessoa? Pessoa,
    int? CofrinhoId)
{
    public const string Vencida = "vencida";
    public const string VenceEmBreve = "vence-em-breve";
    public const string SaldoNegativo = "saldo-negativo";

    public static AlertaResponse De(Alerta alerta) => new(
        alerta.Tipo switch
        {
            TipoAlerta.Vencida => Vencida,
            TipoAlerta.VenceEmBreve => VenceEmBreve,
            TipoAlerta.SaldoNegativo => SaldoNegativo,
            _ => throw new ArgumentOutOfRangeException(nameof(alerta), alerta.Tipo, "Tipo de alerta desconhecido."),
        },
        alerta.Mensagem,
        alerta.Vencimento,
        alerta.Referencia.SaidaId,
        alerta.Referencia.CartaoId,
        alerta.Referencia.MesReferencia,
        alerta.Referencia.Pessoa,
        alerta.Referencia.CofrinhoId);
}
