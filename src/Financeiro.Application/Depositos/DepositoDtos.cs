using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Depositos;

/// <summary>
/// Corpo do <c>POST /cofrinhos/{id}/depositos</c> (seção 5 do plano e D-38): data e valor obrigatórios;
/// a conta de origem é obrigatória no cofrinho Compartilhado e, no individual, é a do titular.
/// </summary>
public sealed record DepositoRequest(
    DateOnly? Data,
    decimal? Valor,
    Pessoa? ContaOrigem);

/// <summary>Depósito devolvido pela API (D-38).</summary>
public sealed record DepositoResponse(
    int Id,
    DateOnly Data,
    decimal Valor,
    int CofrinhoId,
    Pessoa ContaOrigem)
{
    public static DepositoResponse De(DepositoCofrinho deposito) => new(
        deposito.Id,
        deposito.Data,
        deposito.Valor,
        deposito.CofrinhoId,
        deposito.ContaOrigem);
}
