namespace Financeiro.Application.Errors;

/// <summary>
/// Dado de entrada inválido. A API devolve 400 com a lista de campos com erro (C-15, D-19).
/// </summary>
public sealed class ValidationException : Exception
{
    public const string DefaultMessage = "Um ou mais campos têm erro.";

    public ValidationException(IDictionary<string, string[]> errors)
        : this(DefaultMessage, errors)
    {
    }

    public ValidationException(string message, IDictionary<string, string[]> errors)
        : base(message)
    {
        Errors = new Dictionary<string, string[]>(errors);
    }

    public ValidationException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] })
    {
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
