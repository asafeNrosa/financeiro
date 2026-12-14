using Financeiro.Application.Categorias;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-01 e B-05: endpoints de categorias (seção 5 do plano e D-25). Só chamam o serviço (C-07).</summary>
public static class CategoriaEndpoints
{
    public static RouteGroupBuilder MapCategoriaEndpoints(this RouteGroupBuilder api)
    {
        var categorias = api.MapGroup("/categorias");

        categorias.MapGet("/", async (CategoriaService service, bool? ativas, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(ativas == true, cancellationToken)));

        categorias.MapPost("/", async (CategoriaService service, CategoriaRequest request, CancellationToken cancellationToken) =>
        {
            var categoria = await service.CriarAsync(request, cancellationToken);
            return TypedResults.Created((string?)null, categoria);
        });

        categorias.MapPut("/{id:int}", async (CategoriaService service, int id, CategoriaRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.RenomearAsync(id, request, cancellationToken)));

        categorias.MapPost("/{id:int}/desativar", async (CategoriaService service, int id, CancellationToken cancellationToken) =>
        {
            await service.DesativarAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        categorias.MapPost("/{id:int}/reativar", async (CategoriaService service, int id, CancellationToken cancellationToken) =>
        {
            await service.ReativarAsync(id, cancellationToken);
            return TypedResults.NoContent();
        });

        return api;
    }
}
