using Financeiro.Application.Paineis;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-15, RF-16 e D-15: endpoint do painel (seção 5 do plano e D-42). Só chama o serviço (C-07).</summary>
public static class PainelEndpoints
{
    public static RouteGroupBuilder MapPainelEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/painel", async (PainelService service, int? ano, int? mes, string? posicao, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ObterAsync(ano, mes, posicao, cancellationToken)));

        return api;
    }
}
