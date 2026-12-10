namespace Financeiro.Application.Repositories;

/// <summary>
/// O banco recusou a gravação por violar uma chave estrangeira, por exemplo ao excluir um cofrinho
/// que ganhou um lançamento ao mesmo tempo (D-27). O repositório traduz o erro do provedor nesta
/// exceção, para a Aplicação não depender do EF Core nem do MariaDB.
/// </summary>
public sealed class ForeignKeyConstraintException(Exception innerException)
    : Exception("A gravação violou uma chave estrangeira do banco.", innerException);
