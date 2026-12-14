using Financeiro.Application.Cofrinhos;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-03 e B-04: endpoints de cofrinhos (seção 5 do plano e D-27). Só chamam o serviço (C-07).</summary>
public static class CofrinhoEndpoints
{
    public static RouteGroupBuilder MapCofrinhoEndpoints(this RouteGroupBuilder api)
    {
        var cofrinhos = api.MapGroup("/cofrinhos");

        cofrinhos.MapGet("/", async (CofrinhoService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(cancellationToken)));

        cofrinhos.MapPost("/", async (CofrinhoService service, CriarCofrinhoRequest request, CancellationToken cancellationToken) =>
        {
            var cofrinho = await service.CriarAsync(request, cancellationToken);
            return TypedResults.Created((string?)null, cofrinho);
        });

        cofrinhos.MapPut("/{id:int}", async (CofrinhoService service, int id, EditarCofrinhoRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.EditarAsync(id, request, cancellationToken)));

        cofrinhos.MapPost("/{id:int}/desativar", async (CofrinhoService service, int id, CancellationToken cancellationToken) =>
        {
            await service.DesativarAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        cofrinhos.MapPost("/{id:int}/reativar", async (CofrinhoService service, int id, CancellationToken cancellationToken) =>
        {
            await service.ReativarAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        cofrinhos.MapDelete("/{id:int}", async (CofrinhoService service, int id, CancellationToken cancellationToken) =>
        {
            await service.ExcluirAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        cofrinhos.MapGet("/{id:int}/saldo", async (CofrinhoService service, int id, DateOnly? data, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ObterSaldoAsync(id, data, cancellationToken)));

        return api;
    }
}
