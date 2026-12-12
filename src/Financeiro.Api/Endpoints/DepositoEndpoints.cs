using Financeiro.Application.Depositos;
using Financeiro.Domain.Enums;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-10, RF-12, RF-13 e RN-20: endpoints de depósito em cofrinho (seção 5 do plano, D-38 e D-39). Só chamam o serviço (C-07).</summary>
public static class DepositoEndpoints
{
    public static RouteGroupBuilder MapDepositoEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/cofrinhos/{id:int}/depositos", async (DepositoService service, int id, DepositoRequest request, CancellationToken cancellationToken) =>
        {
            var deposito = await service.CriarAsync(id, request, cancellationToken);
            return TypedResults.Created((string?)null, deposito);
        });

        api.MapGet("/depositos", async (DepositoService service, int? ano, int? mes, Pessoa? pessoa, int? cofrinhoId, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(ano, mes, pessoa, cofrinhoId, cancellationToken)));

        api.MapPut("/depositos/{id:int}", async (DepositoService service, int id, DepositoRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.EditarAsync(id, request, cancellationToken)));

        api.MapDelete("/depositos/{id:int}", async (DepositoService service, int id, CancellationToken cancellationToken) =>
        {
            await service.ExcluirAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        return api;
    }
}
