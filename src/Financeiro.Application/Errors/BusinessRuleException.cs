namespace Financeiro.Application.Errors;

/// <summary>
/// Regra de negócio violada (por exemplo, saldo ficaria negativo). A API devolve 422 (C-15, D-19).
/// </summary>
public sealed class BusinessRuleException(string message) : Exception(message);
