using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Cartoes;

/// <summary>Corpo do <c>POST /cartoes</c>: nome e pessoa obrigatórios; os dois dias juntos ou nenhum (D-28).</summary>
public sealed record CriarCartaoRequest(
    string? Nome,
    Pessoa? Pessoa,
    int? DiaFechamento,
    int? DiaVencimento);

/// <summary>Corpo do <c>PUT /cartoes/{id}</c>: os mesmos campos do cadastro; <c>Ativo</c> não muda (D-28).</summary>
public sealed record EditarCartaoRequest(
    string? Nome,
    Pessoa? Pessoa,
    int? DiaFechamento,
    int? DiaVencimento);

/// <summary>Cartão devolvido pela API (D-28).</summary>
public sealed record CartaoResponse(
    int Id,
    string Nome,
    Pessoa Pessoa,
    int? DiaFechamento,
    int? DiaVencimento,
    bool Ativo)
{
    public static CartaoResponse De(Cartao cartao) => new(
        cartao.Id,
        cartao.Nome,
        cartao.Pessoa,
        cartao.DiaFechamento,
        cartao.DiaVencimento,
        cartao.Ativo);
}
