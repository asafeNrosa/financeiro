using Financeiro.Application.Paineis;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-15 a RF-17 e D-15: endpoints do painel (seção 5 do plano, D-42 a D-45). Só chamam o serviço (C-07).</summary>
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

        api.MapGet("/painel/series", async (
            PainelService service,
            int? ano,
            Pessoa? pessoa,
            int? categoriaId,
            FormaPagamento? forma,
            int? cartaoId,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ObterSeriesAsync(
                ano, new FiltroPainel(pessoa, cartaoId, categoriaId, forma), cancellationToken)));

        api.MapGet("/painel/detalhamento", async (
            PainelService service,
            int? ano,
            int? mes,
            Pessoa? pessoa,
            int? categoriaId,
            FormaPagamento? forma,
            int? cartaoId,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ObterDetalhamentoAsync(
                ano, mes, new FiltroPainel(pessoa, cartaoId, categoriaId, forma), cancellationToken)));

        return api;
    }
}
