namespace Financeiro.Api.Tests.Persistence;

/// <summary>T-17: proteções da fábrica de testes e da camada de Aplicação, sem abrir conexão.</summary>
public class TestDatabaseGuardTests
{
    [Theory]
    [InlineData("Server=localhost;Database=financeiro")]
    [InlineData("Server=localhost;Database=financeiro_test_outro")]
    [InlineData("Server=localhost")]
    [InlineData("")]
    [InlineData(null)]
    public void T17_Fixture_RecusaBancoQueNaoSejaFinanceiroTest(string? connectionString)
    {
        Assert.Throws<InvalidOperationException>(() => TestDatabaseFixture.ValidateTestConnectionString(connectionString));
    }

    [Fact]
    public void T17_Fixture_AceitaOBancoFinanceiroTest()
    {
        const string connectionString = "Server=localhost;Database=financeiro_test";

        Assert.Equal(connectionString, TestDatabaseFixture.ValidateTestConnectionString(connectionString));
    }

    [Fact]
    public void T17_Application_NaoDependeDoEntityFramework()
    {
        var application = typeof(Financeiro.Application.Repositories.ISaidaRepository).Assembly;

        var referencias = application.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);

        Assert.DoesNotContain(referencias, nome => nome.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }
}
