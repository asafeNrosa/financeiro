using Financeiro.Application.Anos;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-20 e RN-18: endpoint da virada de ano (seção 5 do plano e D-47). Só chama o serviço (C-07).</summary>
public static class AnoEndpoints
{
    public static RouteGroupBuilder MapAnoEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/anos/{ano}/virar", async (ViradaDeAnoService service, int ano, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.VirarAsync(ano, cancellationToken)));

        return api;
    }
}
