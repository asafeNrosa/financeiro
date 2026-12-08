using Financeiro.Domain.Entities;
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

    /// <summary>
    /// RN-01 e RN-20: responsável por uma saída. Paga com cofrinho, o responsável é o titular
    /// do cofrinho (Ari ou Asafe) ou, no Compartilhado, a pessoa informada na saída.
    /// Nas demais formas, vale <see cref="Resolver(FormaPagamento, Pessoa?)"/>.
    /// </summary>
    /// <param name="cofrinho">O cofrinho da saída; obrigatório quando a forma é Cofrinho.</param>
    public static Pessoa? Resolver(Saida saida, Cofrinho? cofrinho)
    {
        ArgumentNullException.ThrowIfNull(saida);

        if (saida.FormaPagamento != FormaPagamento.Cofrinho)
        {
            return Resolver(saida.FormaPagamento, saida.Pessoa);
        }

        ArgumentNullException.ThrowIfNull(cofrinho);
        if (cofrinho.Id != saida.CofrinhoId)
        {
            throw new ArgumentException("O cofrinho informado não é o cofrinho da saída.", nameof(cofrinho));
        }

        return cofrinho.Titular switch
        {
            TitularCofrinho.Ari => Pessoa.Ari,
            TitularCofrinho.Asafe => Pessoa.Asafe,
            TitularCofrinho.Compartilhado => saida.PessoaCofrinhoCompartilhado,
            _ => throw new ArgumentOutOfRangeException(nameof(cofrinho), cofrinho.Titular, "Titular de cofrinho desconhecido."),
        };
    }
}
