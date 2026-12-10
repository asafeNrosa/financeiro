using Financeiro.Infrastructure;
using Financeiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>
/// T-17: fábrica dos testes de integração com o banco <c>financeiro_test</c> do MariaDB (seção 6 do plano).
/// A string de conexão vem de <c>ConnectionStrings:FinanceiroTest</c>, lida do user-secrets da Api
/// ou da variável de ambiente <c>ConnectionStrings__FinanceiroTest</c> (C-31).
/// Uma vez por execução, apaga todas as tabelas e aplica as migrations (esquema e carga inicial);
/// entre os testes, <see cref="ResetAsync"/> apaga só o que os testes criaram e mantém a carga das
/// migrations, como as 13 categorias da RF-01 (D-25). Recusa qualquer banco que não seja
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

    /// <summary>
    /// Isola um teste do outro: esvazia as tabelas sem carga inicial e, nas que têm (como <c>Categoria</c>),
    /// apaga só as linhas criadas pelos testes e devolve as da carga aos valores da migration, sem apagá-las.
    /// </summary>
    public async Task ResetAsync()
    {
        var seededTables = GetSeededTables();
        await using var connection = await OpenTestConnectionAsync();
        var tablesToTruncate = (await GetTablesAsync(connection))
            .Where(t => t != MigrationsHistoryTable && seededTables.All(s => s.Table != t))
            .ToList();

        await using var command = new MySqlCommand { Connection = connection };
        var statements = tablesToTruncate.Select(t => $"TRUNCATE TABLE {Quote(t)};").ToList();
        foreach (var seeded in seededTables)
        {
            statements.Add(seeded.BuildRestoreSql(command));
        }

        command.CommandText = WithoutForeignKeyChecks(statements);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Linhas de carga inicial (<c>HasData</c>), lidas do modelo de design usado pelas migrations.</summary>
    private List<SeededTable> GetSeededTables()
    {
        using var context = CreateContext(TimeProvider.System);
        var model = context.GetService<IDesignTimeModel>().Model;

        return model.GetEntityTypes()
            .Select(entityType => new SeededTable(entityType, entityType.GetSeedData().ToList()))
            .Where(seeded => seeded.Rows.Count > 0)
            .ToList();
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
        await using var command = new MySqlCommand(WithoutForeignKeyChecks(statements), connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>FOREIGN_KEY_CHECKS vale só para a sessão; todos os comandos vão na mesma conexão.</summary>
    private static string WithoutForeignKeyChecks(IEnumerable<string> statements) =>
        "SET FOREIGN_KEY_CHECKS = 0; " + string.Join(" ", statements) + " SET FOREIGN_KEY_CHECKS = 1;";

    private static string Quote(string identifier) => "`" + identifier.Replace("`", "``") + "`";

    /// <summary>Uma tabela com carga inicial e as linhas dela, como estão na migration.</summary>
    private sealed record SeededTable(IEntityType EntityType, List<IDictionary<string, object?>> Rows)
    {
        public string Table => EntityType.GetTableName()!;

        /// <summary>
        /// Apaga as linhas que não são da carga e grava de novo os valores da carga nas que são
        /// (<c>INSERT ... ON DUPLICATE KEY UPDATE</c>), sem apagar nenhuma delas.
        /// </summary>
        public string BuildRestoreSql(MySqlCommand command)
        {
            var key = EntityType.FindPrimaryKey()!.Properties.Single();
            var properties = EntityType.GetProperties().ToList();
            var columns = properties.Select(p => Quote(p.GetColumnName())).ToList();

            var keyParameters = new List<string>();
            var values = new List<string>();
            foreach (var row in Rows)
            {
                var parameters = new List<string>();
                foreach (var property in properties)
                {
                    var name = $"@seed{command.Parameters.Count}";
                    var value = row[property.Name];
                    command.Parameters.AddWithValue(name, property.GetValueConverter()?.ConvertToProvider(value) ?? value);
                    parameters.Add(name);
                    if (property == key)
                    {
                        keyParameters.Add(name);
                    }
                }

                values.Add($"({string.Join(", ", parameters)})");
            }

            var table = Quote(Table);
            var updates = columns.Where(c => c != Quote(key.GetColumnName())).Select(c => $"{c} = VALUES({c})");
            return $"DELETE FROM {table} WHERE {Quote(key.GetColumnName())} NOT IN ({string.Join(", ", keyParameters)}); " +
                   $"INSERT INTO {table} ({string.Join(", ", columns)}) VALUES {string.Join(", ", values)} " +
                   $"ON DUPLICATE KEY UPDATE {string.Join(", ", updates)};";
        }
    }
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
