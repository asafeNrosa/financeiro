using Financeiro.Application.Faturas;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-18, D-11 e PA-12: endpoints de faturas de cartão (seção 5 do plano e D-41). Só chamam o serviço (C-07).</summary>
public static class FaturaEndpoints
{
    public static RouteGroupBuilder MapFaturaEndpoints(this RouteGroupBuilder api)
    {
        var faturas = api.MapGroup("/cartoes/{id:int}/faturas");

        faturas.MapGet("/", async (FaturaService service, int id, int? ano, int? mes, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(id, ano, mes, cancellationToken)));

        faturas.MapPost("/{mesReferencia}/pagar", async (
            FaturaService service, int id, string mesReferencia, PagarFaturaRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.PagarAsync(id, mesReferencia, request, cancellationToken)));

        return api;
    }
}
