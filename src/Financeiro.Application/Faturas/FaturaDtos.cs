using Financeiro.Domain.Entities;

namespace Financeiro.Application.Faturas;

/// <summary>Corpo do <c>POST /cartoes/{id}/faturas/{mesReferencia}/pagar</c> (D-41).</summary>
public sealed record PagarFaturaRequest(DateOnly? DataPagamento);

/// <summary>Compra no crédito que compõe a fatura (D-41). <see cref="FaturaVencimento"/> é o gravado na compra (D-09).</summary>
public sealed record CompraDaFaturaResponse(
    int Id,
    DateOnly Data,
    string Descricao,
    int CategoriaId,
    decimal Valor,
    DateOnly? FaturaVencimento,
    int? SerieId,
    int? NumeroParcela)
{
    public static CompraDaFaturaResponse De(Saida compra) => new(
        compra.Id,
        compra.Data,
        compra.Descricao,
        compra.CategoriaId,
        compra.Valor,
        compra.FaturaVencimento,
        compra.SerieId,
        compra.NumeroParcela);
}

/// <summary>
/// Fatura de um cartão num mês de referência (RF-18, D-41). <see cref="Vencimento"/> vem das compras gravadas (B-13);
/// <see cref="Fechamento"/> é calculado com o dia atual do cartão; os dois são nulos no cartão sem dias (D-10).
/// </summary>
public sealed record FaturaResponse(
    int CartaoId,
    DateOnly MesReferencia,
    decimal Total,
    DateOnly? Fechamento,
    DateOnly? Vencimento,
    bool Paga,
    DateOnly? DataPagamento,
    IReadOnlyList<CompraDaFaturaResponse> Compras);
