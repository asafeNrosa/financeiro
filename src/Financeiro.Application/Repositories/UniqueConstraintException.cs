namespace Financeiro.Application.Repositories;

/// <summary>
/// O banco recusou a gravação por violar um índice único (D-25). O repositório traduz o erro do
/// provedor nesta exceção, para a Aplicação não depender do EF Core nem do MariaDB.
/// </summary>
public sealed class UniqueConstraintException(Exception innerException)
    : Exception("A gravação violou um índice único do banco.", innerException);
