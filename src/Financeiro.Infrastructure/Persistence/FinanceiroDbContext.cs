using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Financeiro.Infrastructure.Persistence;

/// <summary>
/// Contexto do EF Core para o MariaDB (D-16). Os mapeamentos ficam em <c>Configurations</c>,
/// para o Domínio não ter nenhum atributo de EF (C-06).
/// </summary>
public sealed class FinanceiroDbContext(DbContextOptions<FinanceiroDbContext> options) : DbContext(options)
{
    public const string CharSet = "utf8mb4";

    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();
    public DbSet<Cartao> Cartoes => Set<Cartao>();
    public DbSet<Cofrinho> Cofrinhos => Set<Cofrinho>();
    public DbSet<SerieSaida> SeriesSaida => Set<SerieSaida>();
    public DbSet<Saida> Saidas => Set<Saida>();
    public DbSet<Entrada> Entradas => Set<Entrada>();
    public DbSet<DepositoCofrinho> DepositosCofrinho => Set<DepositoCofrinho>();
    public DbSet<Transferencia> Transferencias => Set<Transferencia>();
    public DbSet<FaturaPagamento> FaturaPagamentos => Set<FaturaPagamento>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasCharSet(CharSet);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FinanceiroDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // C-10: todo valor monetário é decimal(18,2) (seção 4 do plano).
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);

        // C-11 e D-20: DateTime só é usado para auditoria, sempre em UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    /// <summary>Grava o instante como veio (UTC) e o devolve marcado como UTC na leitura.</summary>
    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        valor => valor.Kind == DateTimeKind.Utc ? valor : valor.ToUniversalTime(),
        valor => DateTime.SpecifyKind(valor, DateTimeKind.Utc));
}
