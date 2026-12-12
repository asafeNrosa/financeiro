namespace Financeiro.Application.Repositories;

/// <summary>
/// O banco desfez a gravação porque outra transação disputava as mesmas linhas: impasse ou espera esgotada por uma
/// trava (D-48). O repositório traduz o erro do provedor nesta exceção, como na <see cref="UniqueConstraintException"/>.
/// </summary>
public sealed class ConcurrentWriteException(Exception innerException)
    : Exception("A gravação foi desfeita por disputa com outra transação.", innerException);
