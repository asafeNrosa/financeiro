using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Infrastructure;
using Financeiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>T-16: mapeamentos conferidos no modelo do EF Core, sem abrir conexão com o banco.</summary>
public class PersistenceModelTests
{
    private static readonly DateTimeOffset Agora = new(2027, 3, 15, 13, 45, 0, TimeSpan.Zero);

    // Sem senha e sem conexão real: o modelo é montado só com a versão fixa do MariaDB.
    private const string ConnectionStringSemBanco = "Server=localhost;Database=financeiro_modelo";

    [Fact]
    public void T16_ValoresMonetarios_SaoDecimal18Com2Casas()
    {
        using var context = CriarContext();

        var decimais = context.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(decimal))
            .ToList();

        Assert.NotEmpty(decimais);
        Assert.All(decimais, p => Assert.Equal("decimal(18,2)", p.GetColumnType()));
    }

    [Fact]
    public void T16_DatasDeNegocio_SaoDateNoBanco_ECriadoEmEhDateTime()
    {
        using var context = CriarContext();
        var propriedades = context.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).ToList();

        var datas = propriedades
            .Where(p => Nullable.GetUnderlyingType(p.ClrType) == typeof(DateOnly) || p.ClrType == typeof(DateOnly))
            .ToList();
        Assert.NotEmpty(datas);
        Assert.All(datas, p => Assert.Equal("date", p.GetColumnType()));

        var criadoEm = propriedades.Where(p => p.Name == CriadoEmInterceptor.PropertyName).ToList();
        Assert.Equal(context.Model.GetEntityTypes().Count(), criadoEm.Count);
        Assert.All(criadoEm, p => Assert.Equal("datetime(6)", p.GetColumnType()));
    }

    [Fact]
    public void T16_Modelo_UsaCharsetUtf8mb4()
    {
        using var context = CriarContext();

        Assert.Equal("utf8mb4", ModeloDeDesign(context).FindAnnotation("MySql:CharSet")?.Value);
    }

    [Theory]
    [InlineData(typeof(Saida))]
    [InlineData(typeof(Entrada))]
    [InlineData(typeof(DepositoCofrinho))]
    [InlineData(typeof(Transferencia))]
    [InlineData(typeof(SerieSaida))]
    public void T16_Movimentos_TemRestricaoDeValorPositivo(Type entidade)
    {
        using var context = CriarContext();

        var restricoes = ModeloDeDesign(context).FindEntityType(entidade)!.GetCheckConstraints();

        Assert.Contains(restricoes, c => c.Sql == "`Valor` > 0");
    }

    [Fact]
    public void T16_Indices_DataSerieEOrigemImportacaoUnica()
    {
        using var context = CriarContext();
        var saida = context.Model.FindEntityType(typeof(Saida))!;
        var entrada = context.Model.FindEntityType(typeof(Entrada))!;

        Assert.Contains(saida.GetIndexes(), i => Colunas(i) == nameof(Saida.Data));
        Assert.Contains(saida.GetIndexes(), i => Colunas(i) == nameof(Saida.SerieId));
        Assert.Contains(entrada.GetIndexes(), i => Colunas(i) == nameof(Entrada.Data));
        Assert.Contains(saida.GetIndexes(), i => Colunas(i) == nameof(Saida.OrigemImportacao) && i.IsUnique);
        Assert.Contains(entrada.GetIndexes(), i => Colunas(i) == nameof(Entrada.OrigemImportacao) && i.IsUnique);
    }

    [Fact]
    public void T16_Migrations_EstaoEmDiaComOModelo()
    {
        using var context = CriarContext();

        Assert.NotEmpty(context.Database.GetMigrations());
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void T16_AoGravar_InfraestruturaPreencheCriadoEmEmUtc()
    {
        var interceptor = new CriadoEmInterceptor(new FixedTimeProvider(Agora));
        using var context = CriarContext(interceptor);
        var entrada = Entrada.Criar(new DateOnly(2027, 3, 15), TipoEntrada.SalarioFixo, 1234.56m, Pessoa.Ari);
        Assert.Equal(default, entrada.CriadoEm);

        context.Entradas.Add(entrada);
        interceptor.PreencherCriadoEm(context);

        Assert.Equal(Agora.UtcDateTime, entrada.CriadoEm);
        Assert.Equal(DateTimeKind.Utc, entrada.CriadoEm.Kind);
    }

    [Fact]
    public void T16_AoGravarDeNovo_NaoAlteraCriadoEmDeRegistroJaExistente()
    {
        var interceptor = new CriadoEmInterceptor(new FixedTimeProvider(Agora));
        using var context = CriarContext(interceptor);
        var cartao = Cartao.Criar("Cartão fictício", Pessoa.Asafe, null, null);
        context.Cartoes.Add(cartao);
        interceptor.PreencherCriadoEm(context);

        // Simula o registro já gravado: chave definitiva e estado Modified.
        context.Entry(cartao).Property(c => c.Id).CurrentValue = 1;
        context.Entry(cartao).State = EntityState.Modified;
        new CriadoEmInterceptor(new FixedTimeProvider(Agora.AddDays(1))).PreencherCriadoEm(context);

        Assert.Equal(Agora.UtcDateTime, cartao.CriadoEm);
    }

    /// <summary>Check constraints e charset só existem no modelo de design, usado pelas migrations.</summary>
    private static IModel ModeloDeDesign(DbContext context) => context.GetService<IDesignTimeModel>().Model;

    private static string Colunas(IIndex indice) =>
        string.Join(",", indice.Properties.Select(p => p.Name));

    private static FinanceiroDbContext CriarContext(CriadoEmInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<FinanceiroDbContext>();
        DependencyInjection.Configure(
            options,
            ConnectionStringSemBanco,
            interceptor ?? new CriadoEmInterceptor(new FixedTimeProvider(Agora)));
        return new FinanceiroDbContext(options.Options);
    }
}
