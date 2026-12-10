using Financeiro.Domain.Entities;

namespace Financeiro.Application.Configuracoes;

/// <summary>Corpo do <c>PUT /configuracao</c>: os três campos são obrigatórios (D-26).</summary>
public sealed record ConfiguracaoRequest(int? AnoInicial, decimal? SaldoInicialContaAri, decimal? SaldoInicialContaAsafe);

/// <summary>Configuração devolvida pela API (D-26).</summary>
public sealed record ConfiguracaoResponse(int AnoInicial, decimal SaldoInicialContaAri, decimal SaldoInicialContaAsafe)
{
    public static ConfiguracaoResponse De(Configuracao configuracao) => new(
        configuracao.AnoInicial,
        configuracao.SaldoInicialContaAri,
        configuracao.SaldoInicialContaAsafe);
}
