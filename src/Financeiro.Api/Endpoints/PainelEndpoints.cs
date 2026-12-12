using Financeiro.Application.Paineis;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-15, RF-16 e D-15: endpoint do painel (seção 5 do plano D-42 e D-43). Só chama o serviço (C-07).</summary>
public static class PainelEndpoints
{
    public static RouteGroupBuilder MapPainelEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/painel", async (
            PainelService service,
            int? ano,
            int? mes,
            string? posicao,
            Pessoa? pessoa,
            int? categoriaId,
            FormaPagamento? forma,
            int? cartaoId,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ObterAsync(
                ano, mes, posicao, new FiltroPainel(pessoa, cartaoId, categoriaId, forma), cancellationToken)));

        return api;
    }
}
