using Financeiro.Application.Importacoes;

namespace Financeiro.Api.Endpoints;

/// <summary>RF-21: endpoint da importação da planilha (seção 5 do plano e D-49). Só chama o serviço (C-07).</summary>
public static class ImportacaoEndpoints
{
    public static RouteGroupBuilder MapImportacaoEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/importacao", async (ImportacaoService service, int? ano, IFormFile? arquivo, CancellationToken cancellationToken) =>
        {
            await using var conteudo = arquivo?.OpenReadStream();
            return TypedResults.Ok(await service.ImportarAsync(
                new ImportacaoRequest(ano, conteudo, arquivo?.Length ?? 0), cancellationToken));
        })
        // D-49: sem login nem cookie (C-29), não há sessão para o token antifalsificação proteger.
        .DisableAntiforgery();

        return api;
    }
}
