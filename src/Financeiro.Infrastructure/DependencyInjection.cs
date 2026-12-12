using Financeiro.Application.Importacoes;
using Financeiro.Application.Repositories;
using Financeiro.Domain;
using Financeiro.Infrastructure.Persistence;
using Financeiro.Infrastructure.Persistence.Repositories;
using Financeiro.Infrastructure.Planilhas;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Financeiro.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Chave da string de conexão do banco <c>financeiro</c> (D-16).</summary>
    public const string ConnectionStringName = "Financeiro";

    /// <summary>Versão do MariaDB usada pelo provedor, sem consultar o servidor (D-16).</summary>
    public static readonly MariaDbServerVersion ServerVersion = new(new Version(11, 8));

    /// <summary>
    /// Registra o <see cref="FinanceiroDbContext"/> e os repositórios (T-17). A string de conexão vem da configuração
    /// (<c>ConnectionStrings:Financeiro</c>), alimentada por user-secrets ou variável de ambiente (C-31).
    /// Ela só é lida quando o contexto é usado pela primeira vez.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<CriadoEmInterceptor>();
        services.TryAddSingleton<IClock, SystemClock>();

        services.AddDbContext<FinanceiroDbContext>((provider, options) =>
            Configure(options, ObterConnectionString(configuration), provider.GetRequiredService<CriadoEmInterceptor>()));

        services.AddScoped<ISaidaRepository, SaidaRepository>();
        services.AddScoped<ISerieSaidaRepository, SerieSaidaRepository>();
        services.AddScoped<IRecorrenteAtivaRepository, SerieSaidaRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IEntradaRepository, EntradaRepository>();
        services.AddScoped<ICofrinhoRepository, CofrinhoRepository>();
        services.AddScoped<ICategoriaRepository, CategoriaRepository>();
        services.AddScoped<IConfiguracaoRepository, ConfiguracaoRepository>();
        services.AddScoped<ICartaoRepository, CartaoRepository>();
        services.AddScoped<IDepositoCofrinhoRepository, DepositoCofrinhoRepository>();
        services.AddScoped<ITransferenciaRepository, TransferenciaRepository>();
        services.AddScoped<IFaturaPagamentoRepository, FaturaPagamentoRepository>();
        services.AddScoped<ICompraNoCreditoRepository, SaidaRepository>();
        services.AddScoped<ISaidaParaAlertaRepository, SaidaRepository>();
        services.AddSingleton<IPlanilhaReader, ClosedXmlPlanilhaReader>();

        return services;
    }

    /// <summary>Configuração do provedor compartilhada pela API e pelos testes de integração.</summary>
    public static DbContextOptionsBuilder Configure(
        DbContextOptionsBuilder options,
        string connectionString,
        CriadoEmInterceptor criadoEmInterceptor) =>
        options
            .UseMySql(connectionString, ServerVersion, mySql =>
                mySql.MigrationsAssembly(typeof(FinanceiroDbContext).Assembly.GetName().Name))
            .AddInterceptors(criadoEmInterceptor);

    private static string ObterConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"A string de conexão 'ConnectionStrings:{ConnectionStringName}' não foi configurada. " +
                "Defina-a com dotnet user-secrets ou com a variável de ambiente " +
                $"ConnectionStrings__{ConnectionStringName}.");
        }

        return connectionString;
    }
}
