using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Entradas;

/// <summary>Corpo do <c>POST /entradas</c> e do <c>PUT /entradas/{id}</c>: data, tipo, valor e pessoa obrigatórios (D-30).</summary>
public sealed record EntradaRequest(
    DateOnly? Data,
    TipoEntrada? Tipo,
    decimal? Valor,
    Pessoa? Pessoa,
    string? Descricao);

/// <summary>Entrada devolvida pela API (D-30). A conta de destino é a conta da <see cref="Pessoa"/>.</summary>
public sealed record EntradaResponse(
    int Id,
    DateOnly Data,
    TipoEntrada Tipo,
    decimal Valor,
    Pessoa Pessoa,
    string? Descricao)
{
    public static EntradaResponse De(Entrada entrada) => new(
        entrada.Id,
        entrada.Data,
        entrada.Tipo,
        entrada.Valor,
        entrada.Pessoa,
        entrada.Descricao);
}
