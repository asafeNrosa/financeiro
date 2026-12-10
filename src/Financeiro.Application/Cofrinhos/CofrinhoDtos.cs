using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Cofrinhos;

/// <summary>Corpo do <c>POST /cofrinhos</c>: nome, titular, saldo inicial e meta obrigatórios (D-27).</summary>
public sealed record CriarCofrinhoRequest(
    string? Nome,
    TitularCofrinho? Titular,
    string? Objetivo,
    decimal? SaldoInicial,
    decimal? Meta);

/// <summary>Corpo do <c>PUT /cofrinhos/{id}</c>: o saldo inicial não é editado (D-27).</summary>
public sealed record EditarCofrinhoRequest(
    string? Nome,
    TitularCofrinho? Titular,
    string? Objetivo,
    decimal? Meta);

/// <summary>Cofrinho devolvido pela API (D-27).</summary>
public sealed record CofrinhoResponse(
    int Id,
    string Nome,
    TitularCofrinho Titular,
    string? Objetivo,
    decimal SaldoInicial,
    decimal Meta,
    bool Ativo)
{
    public static CofrinhoResponse De(Cofrinho cofrinho) => new(
        cofrinho.Id,
        cofrinho.Nome,
        cofrinho.Titular,
        cofrinho.Objetivo,
        cofrinho.SaldoInicial,
        cofrinho.Meta,
        cofrinho.Ativo);
}

/// <summary>RN-06 e RN-07: saldo do cofrinho até a data e percentual da meta, em fração (1 = 100%).</summary>
public sealed record SaldoCofrinhoResponse(int CofrinhoId, DateOnly Data, decimal Saldo, decimal PercentualMeta)
{
    public static SaldoCofrinhoResponse De(int cofrinhoId, DateOnly data, SaldoCofrinho saldo) =>
        new(cofrinhoId, data, saldo.Saldo, saldo.PercentualMeta);
}
