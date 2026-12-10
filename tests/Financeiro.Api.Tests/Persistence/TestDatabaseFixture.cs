using Financeiro.Infrastructure;
using Financeiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>
/// T-17: fábrica dos testes de integração com o banco <c>financeiro_test</c> do MariaDB (seção 6 do plano).
/// A string de conexão vem de <c>ConnectionStrings:FinanceiroTest</c>, lida do user-secrets da Api
/// ou da variável de ambiente <c>ConnectionStrings__FinanceiroTest</c> (C-31).
/// Uma vez por execução, apaga todas as tabelas e aplica as migrations (esquema da migração Inicial);
/// entre os testes, <see cref="ResetAsync"/> esvazia as tabelas. Recusa qualquer banco que não seja
/// <c>financeiro_test</c>, para nunca tocar no banco <c>financeiro</c>.
/// </summary>
public sealed class TestDatabaseFixture : IAsyncLifetime
{
    public const string ConnectionStringName = "FinanceiroTest";
    public const string DatabaseName = "financeiro_test";

    private const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public TestDatabaseFixture()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        ConnectionString = ValidateTestConnectionString(configuration.GetConnectionString(ConnectionStringName));
    }

    /// <summary>String de conexão já conferida: aponta para <c>financeiro_test</c>. Nunca imprimir.</summary>
    public string ConnectionString { get; }

    /// <summary>Falha se a string não existir ou se o banco não for exatamente <c>financeiro_test</c>.</summary>
    public static string ValidateTestConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Configure 'ConnectionStrings:{ConnectionStringName}' (user-secrets da Api ou variável de ambiente " +
                $"ConnectionStrings__{ConnectionStringName}) apontando para o banco {DatabaseName}.");
        }

        var database = new MySqlConnectionStringBuilder(connectionString).Database;
        if (!string.Equals(database, DatabaseName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Os testes de integração só podem usar o banco '{DatabaseName}', mas a string de conexão " +
                $"'{ConnectionStringName}' aponta para '{database}'.");
        }

        return connectionString;
    }

    public async Task InitializeAsync()
    {
        await DropAllTablesAsync();

        await using var context = CreateContext(TimeProvider.System);
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Contexto ligado ao banco de teste, com o relógio de <c>CriadoEm</c> informado.</summary>
    public FinanceiroDbContext CreateContext(TimeProvider timeProvider)
    {
        var options = new DbContextOptionsBuilder<FinanceiroDbContext>();
        DependencyInjection.Configure(options, ConnectionString, new CriadoEmInterceptor(timeProvider));
        return new FinanceiroDbContext(options.Options);
    }

    /// <summary>
    /// Serviços registrados pelo <see cref="DependencyInjection.AddInfrastructure"/>, como na API,
    /// mas apontando para o banco de teste e com o relógio de <c>CriadoEm</c> informado.
    /// </summary>
    public ServiceProvider CreateServices(TimeProvider timeProvider)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{DependencyInjection.ConnectionStringName}"] = ConnectionString,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton(timeProvider);
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    /// <summary>Esvazia todas as tabelas, menos o histórico de migrations, para isolar um teste do outro.</summary>
    public async Task ResetAsync()
    {
        await using var connection = await OpenTestConnectionAsync();
        var tables = (await GetTablesAsync(connection)).Where(t => t != MigrationsHistoryTable).ToList();
        await ExecuteWithoutForeignKeyChecksAsync(connection, tables.Select(t => $"TRUNCATE TABLE {Quote(t)};"));
    }

    private async Task DropAllTablesAsync()
    {
        await using var connection = await OpenTestConnectionAsync();
        var tables = await GetTablesAsync(connection);
        if (tables.Count > 0)
        {
            await ExecuteWithoutForeignKeyChecksAsync(
                connection,
                [$"DROP TABLE IF EXISTS {string.Join(", ", tables.Select(Quote))};"]);
        }
    }

    /// <summary>Abre a conexão e confere, no próprio servidor, que o banco em uso é o de teste.</summary>
    private async Task<MySqlConnection> OpenTestConnectionAsync()
    {
        var connection = new MySqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = new MySqlCommand("SELECT DATABASE();", connection);
        var database = await command.ExecuteScalarAsync() as string;
        if (!string.Equals(database, DatabaseName, StringComparison.Ordinal))
        {
            await connection.DisposeAsync();
            throw new InvalidOperationException(
                $"A conexão de teste está no banco '{database}', e não em '{DatabaseName}'.");
        }

        return connection;
    }

    private static async Task<List<string>> GetTablesAsync(MySqlConnection connection)
    {
        await using var command = new MySqlCommand(
            "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_TYPE = 'BASE TABLE';",
            connection);
        await using var reader = await command.ExecuteReaderAsync();

        var tables = new List<string>();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    private static async Task ExecuteWithoutForeignKeyChecksAsync(MySqlConnection connection, IEnumerable<string> statements)
    {
        // FOREIGN_KEY_CHECKS vale só para esta sessão; os comandos usam a mesma conexão.
        var sql = "SET FOREIGN_KEY_CHECKS = 0; " + string.Join(" ", statements) + " SET FOREIGN_KEY_CHECKS = 1;";
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string Quote(string identifier) => "`" + identifier.Replace("`", "``") + "`";
}

/// <summary>
/// Todos os testes que usam o banco <c>financeiro_test</c> ficam nesta collection: o xUnit roda
/// as classes dela uma de cada vez e cria a <see cref="TestDatabaseFixture"/> uma única vez.
/// </summary>
[CollectionDefinition(Name)]
public sealed class TestDatabaseCollection : ICollectionFixture<TestDatabaseFixture>
{
    public const string Name = "Banco financeiro_test";
}
