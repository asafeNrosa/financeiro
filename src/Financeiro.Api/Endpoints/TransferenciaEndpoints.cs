using Financeiro.Application.Transferencias;
using Financeiro.Domain.Enums;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-11, RF-12, RN-05 e B-07: endpoints de transferências (seção 5 do plano e D-40). Só chamam o serviço (C-07).</summary>
public static class TransferenciaEndpoints
{
    public static RouteGroupBuilder MapTransferenciaEndpoints(this RouteGroupBuilder api)
    {
        var transferencias = api.MapGroup("/transferencias");

        transferencias.MapGet("/", async (TransferenciaService service, int? ano, int? mes, Pessoa? pessoa, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(ano, mes, pessoa, cancellationToken)));

        transferencias.MapPost("/", async (TransferenciaService service, TransferenciaRequest request, CancellationToken cancellationToken) =>
        {
            var transferencia = await service.CriarAsync(request, cancellationToken);
            return TypedResults.Created((string?)null, transferencia);
        });

        transferencias.MapPut("/{id:int}", async (TransferenciaService service, int id, TransferenciaRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.EditarAsync(id, request, cancellationToken)));

        transferencias.MapDelete("/{id:int}", async (TransferenciaService service, int id, CancellationToken cancellationToken) =>
        {
            await service.ExcluirAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        return api;
    }
}
