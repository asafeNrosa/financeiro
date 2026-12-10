using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>
/// T-16: aplica as migrations no banco <c>financeiro_test</c> do MariaDB (seção 6 do plano).
/// A conexão e a proteção contra outro banco vêm da <see cref="TestDatabaseFixture"/> (T-17).
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public class MigrationIntegrationTests(TestDatabaseFixture database)
{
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

    private FinanceiroDbContext CriarContextDeTeste() => database.CreateContext(new FixedTimeProvider(Agora));
}
