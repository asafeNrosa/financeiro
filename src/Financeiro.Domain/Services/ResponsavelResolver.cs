using Financeiro.Domain.Enums;

namespace Financeiro.Domain.Services;

/// <summary>
/// RN-01: o responsável de um lançamento é a pessoa da forma de pagamento.
/// Formas sem pessoa ("A definir", Boleto/Débito automático e Dinheiro) ficam sem responsável.
/// </summary>
public static class ResponsavelResolver
{
    public static Pessoa? Resolver(FormaPagamento forma, Pessoa? pessoa) => forma switch
    {
        FormaPagamento.Pix
            or FormaPagamento.Debito
            or FormaPagamento.Credito
            or FormaPagamento.Vr
            or FormaPagamento.Vt
            or FormaPagamento.Cofrinho => pessoa,

        FormaPagamento.ADefinir
            or FormaPagamento.BoletoDebitoAuto
            or FormaPagamento.Dinheiro => null,

        _ => throw new ArgumentOutOfRangeException(nameof(forma), forma, "Forma de pagamento desconhecida."),
    };
}
