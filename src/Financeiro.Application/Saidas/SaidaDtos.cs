using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Saidas;

/// <summary>
/// Corpo do <c>POST /saidas</c>: saída única (D-31) ou, com <see cref="Recorrencia"/> ou <see cref="Parcelas"/>,
/// série recorrente ou parcelada (D-33). Campos que não se aplicam à forma são recusados.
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
    DateOnly? Vencimento = null,
    RecorrenciaRequest? Recorrencia = null,
    int? Parcelas = null)
{
    /// <summary>D-33: o corpo descreve uma série quando traz recorrência ou parcelas.</summary>
    public bool EhSerie => Recorrencia is not null || Parcelas is not null;
}

/// <summary>Recorrência da série (D-33): <c>tipo</c> obrigatório, só <c>"mensal"</c>; <c>fim</c> opcional (vale o mês dela).</summary>
public sealed record RecorrenciaRequest(string? Tipo, DateOnly? Fim = null);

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

/// <summary>Série criada pelo <c>POST /saidas</c> (D-33, D-34), com as saídas geradas no formato do <c>GET /saidas</c>.</summary>
public sealed record SerieSaidaResponse(
    int Id,
    TipoSerie Tipo,
    string Descricao,
    int CategoriaId,
    decimal Valor,
    FormaPagamento Forma,
    Pessoa? Pessoa,
    int? CartaoId,
    int? CofrinhoId,
    Pessoa? PessoaCofrinho,
    int DiaVencimento,
    DateOnly DataInicio,
    DateOnly? DataFim,
    int? TotalParcelas,
    bool Ativa,
    IReadOnlyList<SaidaResponse> Saidas)
{
    public static SerieSaidaResponse De(SerieSaida serie, IReadOnlyList<SaidaResponse> saidas) => new(
        serie.Id,
        serie.Tipo,
        serie.Descricao,
        serie.CategoriaId,
        serie.Valor,
        serie.Forma,
        serie.Pessoa,
        serie.CartaoId,
        serie.CofrinhoId,
        serie.PessoaCofrinhoCompartilhado,
        serie.DiaVencimento,
        serie.DataInicio,
        serie.DataFim,
        serie.TotalParcelas,
        serie.Ativa,
        saidas);
}

/// <summary>Corpo do <c>POST /saidas/{id}/pagar</c> (RF-08, D-36): a data do pagamento, obrigatória.</summary>
public sealed record PagarSaidaRequest(DateOnly? DataPagamento);
