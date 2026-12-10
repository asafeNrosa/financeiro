using Financeiro.Application.Configuracoes;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-04 e RN-21: <c>GET/PUT /configuracao</c> (seção 5 do plano e D-26). Só chamam o serviço (C-07).</summary>
public static class ConfiguracaoEndpoints
{
    public static RouteGroupBuilder MapConfiguracaoEndpoints(this RouteGroupBuilder api)
    {
        var configuracao = api.MapGroup("/configuracao");

        configuracao.MapGet("/", async (ConfiguracaoService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ObterAsync(cancellationToken)));

        configuracao.MapPut("/", async (ConfiguracaoService service, ConfiguracaoRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.InformarAsync(request, cancellationToken)));

        return api;
    }
}
