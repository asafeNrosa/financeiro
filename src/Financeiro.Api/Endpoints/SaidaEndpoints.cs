using Financeiro.Application.Saidas;
using Financeiro.Domain.Enums;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-06, RN-08 e RN-19: criar e listar saídas únicas (seção 5 do plano e D-31). Só chamam o serviço (C-07).</summary>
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

        saidas.MapPost("/", async (SaidaService service, SaidaRequest request, CancellationToken cancellationToken) =>
        {
            var saida = await service.CriarAsync(request, cancellationToken);
            return TypedResults.Created((string?)null, saida);
        });

        return api;
    }
}
