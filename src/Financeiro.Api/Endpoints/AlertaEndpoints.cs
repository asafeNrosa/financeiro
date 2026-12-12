using Financeiro.Application.Alertas;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-19, RN-17 e RN-19: endpoint de alertas (seção 5 do plano e D-46). Só chama o serviço (C-07).</summary>
public static class AlertaEndpoints
{
    public static RouteGroupBuilder MapAlertaEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/alertas", async (AlertaService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(cancellationToken)));

        return api;
    }
}
