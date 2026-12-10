using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Application.Configuracoes;

/// <summary>RF-04 e RN-21: ano inicial e saldo inicial das contas, informados uma única vez (D-26).</summary>
public sealed class ConfiguracaoService(IConfiguracaoRepository repository)
{
    public const string NaoInformadaMessage = "A configuração ainda não foi informada.";
    public const string GravacaoSimultaneaMessage =
        "A configuração foi informada ao mesmo tempo por outra requisição. Tente novamente.";

    public async Task<ConfiguracaoResponse> ObterAsync(CancellationToken cancellationToken = default)
    {
        var configuracao = await repository.GetAsync(cancellationToken)
            ?? throw new NotFoundException(NaoInformadaMessage);
        return ConfiguracaoResponse.De(configuracao);
    }

    /// <summary>
    /// O primeiro envio cria a configuração; os seguintes só corrigem os saldos do ano inicial.
    /// Ano diferente do inicial é recusado pela entidade com 422 (RN-21).
    /// </summary>
    public async Task<ConfiguracaoResponse> InformarAsync(ConfiguracaoRequest request, CancellationToken cancellationToken = default)
    {
        var (ano, ari, asafe) = Validar(request);

        var configuracao = await repository.GetAsync(cancellationToken);
        if (configuracao is not null)
        {
            configuracao.InformarSaldosIniciais(ano, ari, asafe);
            await repository.UpdateAsync(configuracao, cancellationToken);
            return ConfiguracaoResponse.De(configuracao);
        }

        configuracao = Configuracao.Criar(ano, ari, asafe);
        try
        {
            await repository.AddAsync(configuracao, cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            // D-26: dois primeiros envios ao mesmo tempo; quem perdeu tenta de novo e cai na regra da RN-21.
            throw new BusinessRuleException(GravacaoSimultaneaMessage);
        }

        return ConfiguracaoResponse.De(configuracao);
    }

    private static (int Ano, decimal Ari, decimal Asafe) Validar(ConfiguracaoRequest request)
    {
        var erros = new Dictionary<string, string[]>();
        if (request.AnoInicial is null)
        {
            erros["anoInicial"] = ["Informe o ano inicial."];
        }

        if (request.SaldoInicialContaAri is null)
        {
            erros["saldoInicialContaAri"] = ["Informe o saldo inicial da conta de Ari."];
        }

        if (request.SaldoInicialContaAsafe is null)
        {
            erros["saldoInicialContaAsafe"] = ["Informe o saldo inicial da conta de Asafe."];
        }

        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }

        return (request.AnoInicial!.Value, request.SaldoInicialContaAri!.Value, request.SaldoInicialContaAsafe!.Value);
    }
}
