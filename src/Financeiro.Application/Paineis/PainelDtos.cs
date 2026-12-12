using Financeiro.Domain.Services;

namespace Financeiro.Application.Paineis;

/// <summary>Os 7 indicadores do painel (RF-15, D-42). Nada disso é gravado (C-09).</summary>
public sealed record PainelResponse(
    decimal Disponivel,
    decimal Reservado,
    decimal Comprometido,
    decimal Patrimonio,
    decimal SaldoLivre,
    decimal Entradas,
    decimal Saidas)
{
    public static PainelResponse De(Painel painel, TotaisDoPeriodo totais) => new(
        painel.Disponivel,
        painel.Reservado,
        painel.Comprometido,
        painel.PatrimonioTotal,
        painel.SaldoLivre,
        totais.Entradas,
        totais.Saidas);
}
