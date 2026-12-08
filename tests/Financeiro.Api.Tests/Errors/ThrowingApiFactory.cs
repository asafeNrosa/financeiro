using Financeiro.Application.Errors;
using Financeiro.Domain.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Errors;

/// <summary>
/// Sobe a API real e acrescenta, só no teste, rotas que lançam cada tipo de exceção.
/// As rotas ficam no fim do pipeline, dentro do tratador global de erros da API.
/// </summary>
public sealed class ThrowingApiFactory : WebApplicationFactory<Program>
{
    public const string SecretMessage = "detalhe interno que não pode vazar";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ThrowingRoutesStartupFilter>());
    }

    private sealed class ThrowingRoutesStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Use(async (context, nextMiddleware) =>
            {
                switch (context.Request.Path.Value)
                {
                    case "/teste/validacao":
                        throw new ValidationException(new Dictionary<string, string[]>
                        {
                            ["valor"] = ["O valor deve ser maior que zero."],
                            ["descricao"] = ["A descrição é obrigatória."],
                        });
                    case "/teste/dominio":
                        throw new DomainException("valor", "O valor deve ser maior que zero.");
                    case "/teste/nao-encontrado":
                        throw new NotFoundException("Conta não encontrada.");
                    case "/teste/regra":
                        throw new BusinessRuleException("O saldo da conta ficaria negativo.");
                    case "/teste/regra-dominio":
                        throw new RegraDeNegocioException("Lançamento recusado: o saldo da conta de Asafe ficaria negativo.");
                    case "/teste/inesperado":
                        throw new InvalidOperationException(SecretMessage);
                    default:
                        await nextMiddleware(context);
                        break;
                }
            });
        };
    }
}
