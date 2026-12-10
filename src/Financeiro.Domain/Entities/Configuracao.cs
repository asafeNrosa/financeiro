using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

/// <summary>
/// RF-04 e RN-21: ano inicial e saldo inicial das contas de Ari e Asafe, numa única linha (D-26).
/// O saldo inicial vale só para o ano inicial; nos anos seguintes ele vem da virada de ano (RN-18, D-05).
/// </summary>
public sealed class Configuracao
{
    /// <summary>D-26: a configuração é uma linha só, sempre com este id.</summary>
    public const int IdUnico = 1;

    public const int AnoMinimo = 1;
    public const int AnoMaximo = 9999;

    private Configuracao()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public int AnoInicial { get; private set; }
    public decimal SaldoInicialContaAri { get; private set; }
    public decimal SaldoInicialContaAsafe { get; private set; }

    public static Configuracao Criar(int anoInicial, decimal saldoInicialContaAri, decimal saldoInicialContaAsafe) => new()
    {
        Id = IdUnico,
        AnoInicial = ValidarAno(anoInicial),
        SaldoInicialContaAri = Guard.NaoNegativo(saldoInicialContaAri, "saldoInicialContaAri"),
        SaldoInicialContaAsafe = Guard.NaoNegativo(saldoInicialContaAsafe, "saldoInicialContaAsafe"),
    };

    /// <summary>
    /// RN-21 e D-26: corrige os saldos iniciais, mas só do ano inicial. Outro ano é recusado:
    /// o saldo inicial dos anos seguintes vem da virada de ano, e o ano inicial não muda.
    /// </summary>
    public void InformarSaldosIniciais(int ano, decimal saldoInicialContaAri, decimal saldoInicialContaAsafe)
    {
        ValidarAno(ano);
        var ari = Guard.NaoNegativo(saldoInicialContaAri, "saldoInicialContaAri");
        var asafe = Guard.NaoNegativo(saldoInicialContaAsafe, "saldoInicialContaAsafe");

        if (ano != AnoInicial)
        {
            throw new RegraDeNegocioException(
                $"O saldo inicial só pode ser informado para o ano inicial ({AnoInicial}). " +
                "Nos anos seguintes ele vem da virada de ano.");
        }

        SaldoInicialContaAri = ari;
        SaldoInicialContaAsafe = asafe;
    }

    private static int ValidarAno(int ano) =>
        ano is < AnoMinimo or > AnoMaximo
            ? throw new DomainException("anoInicial", $"O ano inicial deve estar entre {AnoMinimo} e {AnoMaximo}.")
            : ano;
}
