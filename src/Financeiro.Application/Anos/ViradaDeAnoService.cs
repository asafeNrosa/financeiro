using Financeiro.Application.Errors;
using Financeiro.Application.Paineis;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Anos;

/// <summary>
/// RF-20, RN-18 e D-47: vira o ano, estendendo as recorrentes ativas. Os saldos não são copiados, porque são calculados
/// desde o início (D-05), e as parcelas já existem (B-02). As saídas geradas não passam pelo <see cref="SaldoGuard"/> (PA-09).
/// </summary>
public sealed class ViradaDeAnoService(
    IRecorrenteAtivaRepository recorrentes,
    ISaidaRepository saidas,
    ICartaoRepository cartoes,
    ICofrinhoRepository cofrinhos,
    IConfiguracaoRepository configuracoes,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const string ViradaSimultaneaMessage =
        "O ano foi virado ao mesmo tempo por outra requisição. Tente novamente.";

    /// <summary>
    /// Gera tudo e grava numa única transação: ou todas as séries são estendidas, ou nenhuma (D-33). Repetir não cria
    /// nada (B-14); se outra virada gravar ao mesmo tempo, o índice único recusa esta, que é desfeita e devolve 422 (D-48).
    /// </summary>
    public async Task<ViradaDeAnoResponse> VirarAsync(int ano, CancellationToken cancellationToken = default)
    {
        if (ano is < PainelService.AnoMinimo or > PainelService.AnoMaximo)
        {
            throw new ValidationException(
                "ano", $"O ano deve estar entre {PainelService.AnoMinimo} e {PainelService.AnoMaximo}.");
        }

        // D-47: não há como desfazer a virada; o limite evita que um ano digitado errado gere décadas de lançamentos.
        var anoMaximo = clock.Hoje().Year + 1;
        if (ano > anoMaximo)
        {
            throw new BusinessRuleException($"Só é possível virar até o ano seguinte ao atual ({anoMaximo}).");
        }

        // RN-21: o primeiro ano tem saldo digitado; a virada só cria os seguintes.
        if (await configuracoes.GetAsync(cancellationToken) is { } configuracao && ano <= configuracao.AnoInicial)
        {
            throw new BusinessRuleException(
                $"Só é possível virar para um ano depois do ano inicial ({configuracao.AnoInicial}).");
        }

        IReadOnlyList<(SerieSaida Serie, IReadOnlyList<Saida> Saidas)> estendidas = [];
        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async token => estendidas = await EstenderAsync(ano, token), cancellationToken);
        }
        catch (Exception exception) when (exception is UniqueConstraintException or ConcurrentWriteException)
        {
            throw new BusinessRuleException(ViradaSimultaneaMessage);
        }

        return new ViradaDeAnoResponse(
            ano,
            estendidas.Sum(e => e.Saidas.Count),
            estendidas.Select(e => SerieEstendidaResponse.De(e.Serie, e.Saidas)).ToList());
    }

    private async Task<IReadOnlyList<(SerieSaida Serie, IReadOnlyList<Saida> Saidas)>> EstenderAsync(
        int ano, CancellationToken cancellationToken)
    {
        var estendidas = new List<(SerieSaida Serie, IReadOnlyList<Saida> Saidas)>();
        var cartoesPorId = (await cartoes.ListAsync(cancellationToken)).ToDictionary(c => c.Id);
        var cofrinhosPorId = (await cofrinhos.ListAsync(cancellationToken)).ToDictionary(c => c.Id);

        foreach (var (serie, ultimaOcorrencia) in await recorrentes.ListRecorrentesAtivasAsync(cancellationToken))
        {
            if (!ViradaDeAno.Continua(serie, ano))
            {
                continue;
            }

            var geradas = SaidasDaSerie.Gerar(
                serie,
                ano,
                ViradaDeAno.PrimeiroMesAGerar(serie, ultimaOcorrencia),
                serie.CartaoId is { } cartaoId ? cartoesPorId[cartaoId] : null,
                serie.CofrinhoId is { } cofrinhoId ? cofrinhosPorId[cofrinhoId] : null);
            if (geradas.Count > 0)
            {
                estendidas.Add((serie, geradas));
            }
        }

        await saidas.AddRangeAsync(estendidas.SelectMany(e => e.Saidas), cancellationToken);

        return estendidas;
    }
}
