namespace Financeiro.Domain.Errors;

/// <summary>
/// Dado que viola uma regra das entidades do Domínio (por exemplo, valor zero).
/// A API devolve 400 com o campo e a mensagem.
/// </summary>
public sealed class DomainException(string campo, string message) : Exception(message)
{
    public string Campo { get; } = campo;
}
