namespace Financeiro.Domain.Errors;

/// <summary>
/// Regra de negócio do Domínio violada (por exemplo, saldo ficaria negativo, RN-19).
/// A API devolve 422 com ProblemDetails (C-15, D-19).
/// </summary>
public sealed class RegraDeNegocioException(string message) : Exception(message);
