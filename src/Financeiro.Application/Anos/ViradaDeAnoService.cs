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
    /// <summary>Gera tudo e grava numa única transação: ou todas as séries são estendidas, ou nenhuma (D-33).</summary>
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

        var estendidas = new List<(SerieSaida Serie, IReadOnlyList<Saida> Saidas)>();
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var cartoesPorId = (await cartoes.ListAsync(token)).ToDictionary(c => c.Id);
            var cofrinhosPorId = (await cofrinhos.ListAsync(token)).ToDictionary(c => c.Id);

            foreach (var (serie, ultimaOcorrencia) in await recorrentes.ListRecorrentesAtivasAsync(token))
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

            await saidas.AddRangeAsync(estendidas.SelectMany(e => e.Saidas), token);
        }, cancellationToken);

        return new ViradaDeAnoResponse(
            ano,
            estendidas.Sum(e => e.Saidas.Count),
            estendidas.Select(e => SerieEstendidaResponse.De(e.Serie, e.Saidas)).ToList());
    }
}
