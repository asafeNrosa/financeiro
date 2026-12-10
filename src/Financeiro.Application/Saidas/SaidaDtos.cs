using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Saidas;

/// <summary>
/// Corpo do <c>POST /saidas</c> para saída única (D-31). Recorrência e parcelas são da T-24.
/// Campos que não se aplicam à forma são recusados.
/// </summary>
public sealed record SaidaRequest(
    DateOnly? Data,
    int? CategoriaId,
    string? Descricao,
    decimal? Valor,
    FormaPagamento? Forma,
    Pessoa? Pessoa = null,
    int? CartaoId = null,
    int? CofrinhoId = null,
    Pessoa? PessoaCofrinho = null,
    DateOnly? Vencimento = null);

/// <summary>Saída devolvida pela API (D-31), com o <see cref="Responsavel"/> calculado pela RN-01 e pela RN-20.</summary>
public sealed record SaidaResponse(
    int Id,
    DateOnly Data,
    int CategoriaId,
    string Descricao,
    decimal Valor,
    FormaPagamento Forma,
    Pessoa? Pessoa,
    int? CartaoId,
    int? CofrinhoId,
    Pessoa? PessoaCofrinho,
    DateOnly? Vencimento,
    SituacaoConta Situacao,
    DateOnly? DataPagamento,
    DateOnly? FaturaReferencia,
    DateOnly? FaturaVencimento,
    int? SerieId,
    int? NumeroParcela,
    Pessoa? Responsavel)
{
    public static SaidaResponse De(Saida saida, Pessoa? responsavel) => new(
        saida.Id,
        saida.Data,
        saida.CategoriaId,
        saida.Descricao,
        saida.Valor,
        saida.FormaPagamento,
        saida.Pessoa,
        saida.CartaoId,
        saida.CofrinhoId,
        saida.PessoaCofrinhoCompartilhado,
        saida.Vencimento,
        saida.Situacao,
        saida.DataPagamento,
        saida.FaturaReferencia,
        saida.FaturaVencimento,
        saida.SerieId,
        saida.NumeroParcela,
        responsavel);
}
