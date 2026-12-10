using Financeiro.Infrastructure;
using Financeiro.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>
/// T-18: sobe a API real em memória (D-21) ligada ao banco <c>financeiro_test</c>. Usa o ambiente
/// "Testing", que não carrega o user-secrets, e sobrescreve <c>ConnectionStrings:Financeiro</c> por último.
/// </summary>
public sealed class TestApiFactory(TestDatabaseFixture database) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{DependencyInjection.ConnectionStringName}"] = database.ConnectionString,
            }));
    }

    /// <summary>Confere que a API montada está mesmo no banco de teste antes de qualquer requisição.</summary>
    public TestApiFactory EnsureTestDatabase()
    {
        using var scope = Services.CreateScope();
        var connectionString = scope.ServiceProvider.GetRequiredService<FinanceiroDbContext>().Database.GetConnectionString();
        var databaseName = new MySqlConnectionStringBuilder(connectionString ?? string.Empty).Database;
        if (databaseName != TestDatabaseFixture.DatabaseName)
        {
            throw new InvalidOperationException(
                $"A API de teste está no banco '{databaseName}', e não em '{TestDatabaseFixture.DatabaseName}'.");
        }

        return this;
    }
}
