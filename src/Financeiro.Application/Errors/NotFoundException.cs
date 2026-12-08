namespace Financeiro.Application.Errors;

/// <summary>
/// Recurso inexistente. A API devolve 404 (C-15, D-19).
/// </summary>
public sealed class NotFoundException(string message) : Exception(message);
