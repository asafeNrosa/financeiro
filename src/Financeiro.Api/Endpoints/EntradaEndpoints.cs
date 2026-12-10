using Financeiro.Application.Entradas;
using Financeiro.Domain.Enums;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-09, RN-14 e PA-06: endpoints de entradas (seção 5 do plano e D-30). Só chamam o serviço (C-07).</summary>
public static class EntradaEndpoints
{
    public static RouteGroupBuilder MapEntradaEndpoints(this RouteGroupBuilder api)
    {
        var entradas = api.MapGroup("/entradas");

        entradas.MapGet("/", async (EntradaService service, int? ano, int? mes, Pessoa? pessoa, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(ano, mes, pessoa, cancellationToken)));

        entradas.MapPost("/", async (EntradaService service, EntradaRequest request, CancellationToken cancellationToken) =>
        {
            var entrada = await service.CriarAsync(request, cancellationToken);
            return TypedResults.Created((string?)null, entrada);
        });

        entradas.MapPut("/{id:int}", async (EntradaService service, int id, EntradaRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.EditarAsync(id, request, cancellationToken)));

        entradas.MapDelete("/{id:int}", async (EntradaService service, int id, CancellationToken cancellationToken) =>
        {
            await service.ExcluirAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        return api;
    }
}
