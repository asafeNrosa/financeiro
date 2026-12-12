using Financeiro.Application.Saidas;
using Financeiro.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-06, RN-08 e RN-19: criar e listar saídas únicas (D-31); RF-07 e RF-08: criar séries (D-33); RF-12 e B-06: editar e excluir (D-35); RF-08 e B-12: marcar conta fixa como paga (D-36). Só chamam o serviço (C-07).</summary>
public static class SaidaEndpoints
{
    public static RouteGroupBuilder MapSaidaEndpoints(this RouteGroupBuilder api)
    {
        var saidas = api.MapGroup("/saidas");

        saidas.MapGet("/", async (
            SaidaService service,
            int? ano,
            int? mes,
            Pessoa? pessoa,
            int? categoriaId,
            FormaPagamento? forma,
            int? cartaoId,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListarAsync(ano, mes, pessoa, categoriaId, forma, cartaoId, cancellationToken)));

        // D-33: com recorrência ou parcelas, o corpo é de uma série; sem elas, de uma saída única (D-31).
        saidas.MapPost("/", async Task<Results<Created<SaidaResponse>, Created<SerieSaidaResponse>>> (
            SaidaService service, SaidaRequest request, CancellationToken cancellationToken) =>
            request.EhSerie
                ? TypedResults.Created((string?)null, await service.CriarSerieAsync(request, cancellationToken))
                : TypedResults.Created((string?)null, await service.CriarAsync(request, cancellationToken)));

        // D-35: escopo somente-esta (padrão) ou esta-e-proximas, lido e validado pelo serviço.
        saidas.MapPut("/{id:int}", async (
            SaidaService service, int id, string? escopo, SaidaRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.EditarAsync(id, escopo, request, cancellationToken)));

        saidas.MapDelete("/{id:int}", async (SaidaService service, int id, string? escopo, CancellationToken cancellationToken) =>
        {
            await service.ExcluirAsync(id, escopo, cancellationToken);
            return TypedResults.NoContent();
        });

        // D-36: marcar conta fixa como paga; a data do pagamento vem no corpo.
        saidas.MapPost("/{id:int}/pagar", async (
            SaidaService service, int id, PagarSaidaRequest request, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.MarcarComoPagaAsync(id, request, cancellationToken)));

        return api;
    }
}
