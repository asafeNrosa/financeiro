namespace Financeiro.Api.Endpoints;

public static class HealthEndpoints
{
    public static RouteGroupBuilder MapHealthEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/saude", () => TypedResults.Ok(new { status = "ok" }));
        return api;
    }
}
