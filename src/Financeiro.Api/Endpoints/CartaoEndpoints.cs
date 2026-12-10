using Financeiro.Application.Cartoes;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-05 e H-15: endpoints de cartões (seção 5 do plano e D-28). Só chamam o serviço (C-07).</summary>
public static class CartaoEndpoints
{
    public static RouteGroupBuilder MapCartaoEndpoints(this RouteGroupBuilder api)
    {
        var cartoes = api.MapGroup("/cartoes");

        cartoes.MapGet("/", async (CartaoService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(cancellationToken)));

        cartoes.MapPost("/", async (CartaoService service, CriarCartaoRequest request, CancellationToken cancellationToken) =>
        {
            var cartao = await service.CriarAsync(request, cancellationToken);
            return TypedResults.Created((string?)null, cartao);
        });

        cartoes.MapPut("/{id:int}", async (CartaoService service, int id, EditarCartaoRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.EditarAsync(id, request, cancellationToken)));

        return api;
    }
}
