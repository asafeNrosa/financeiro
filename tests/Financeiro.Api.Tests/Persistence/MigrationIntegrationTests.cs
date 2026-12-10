using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Infrastructure;
using Financeiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>
/// T-16: aplica as migrations no banco <c>financeiro_test</c> do MariaDB (seção 6 do plano).
/// A string de conexão vem de <c>ConnectionStrings:FinanceiroTest</c>, lida do user-secrets da Api
/// ou da variável de ambiente <c>ConnectionStrings__FinanceiroTest</c> (C-31).
/// </summary>
public class MigrationIntegrationTests
{
    public const string ConnectionStringName = "FinanceiroTest";
    public const string DatabaseName = "financeiro_test";

    private static readonly DateTimeOffset Agora = new(2027, 3, 15, 13, 45, 0, TimeSpan.Zero);

    private static readonly string[] TabelasEsperadas =
    [
        "Cartao", "Cofrinho", "DepositoCofrinho", "Entrada", "FaturaPagamento", "Saida", "SerieSaida", "Transferencia",
    ];

    [Fact]
    public async Task T16_Migration_CriaAsTabelasNoBancoDeTeste()
    {
        await using var context = CriarContextDeTeste();

        await context.Database.MigrateAsync();

        var tabelas = await context.Database
            .SqlQuery<string>($"SELECT TABLE_NAME AS `Value` FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE()")
            .ToListAsync();
        Assert.All(TabelasEsperadas, t => Assert.Contains(t, tabelas));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task T16_GravarEntrada_PreencheCriadoEmEPreservaCentavosEData()
    {
        await using var context = CriarContextDeTeste();
        await context.Database.MigrateAsync();
        await using var transacao = await context.Database.BeginTransactionAsync();

        var entrada = Entrada.Criar(new DateOnly(2027, 3, 15), TipoEntrada.SalarioFixo, 1234.56m, Pessoa.Ari);
        context.Entradas.Add(entrada);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var lida = await context.Entradas.SingleAsync(e => e.Id == entrada.Id);
        Assert.Equal(1234.56m, lida.Valor);
        Assert.Equal(new DateOnly(2027, 3, 15), lida.Data);
        Assert.Equal(Agora.UtcDateTime, lida.CriadoEm);
        Assert.Equal(DateTimeKind.Utc, lida.CriadoEm.Kind);

        await transacao.RollbackAsync();
    }

    private static FinanceiroDbContext CriarContextDeTeste()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            $"Configure 'ConnectionStrings:{ConnectionStringName}' (user-secrets da Api ou variável de ambiente " +
            $"ConnectionStrings__{ConnectionStringName}) apontando para o banco {DatabaseName}.");

        // Proteção: estes testes só podem migrar e gravar no banco de teste.
        Assert.Equal(DatabaseName, new MySqlConnectionStringBuilder(connectionString).Database);

        var options = new DbContextOptionsBuilder<FinanceiroDbContext>();
        DependencyInjection.Configure(options, connectionString!, new CriadoEmInterceptor(new FixedTimeProvider(Agora)));
        return new FinanceiroDbContext(options.Options);
    }
}
