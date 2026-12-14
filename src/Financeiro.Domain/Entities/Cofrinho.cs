using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

/// <summary>RF-03: cofrinho com titular, objetivo, saldo inicial e meta. Desativado, continua com o histórico (B-04, D-27).</summary>
public sealed class Cofrinho
{
    public const int NomeMaxLength = 100;
    public const int ObjetivoMaxLength = 200;

    private Cofrinho()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public TitularCofrinho Titular { get; private set; }
    public string? Objetivo { get; private set; }
    public decimal SaldoInicial { get; private set; }
    public decimal Meta { get; private set; }
    public bool Ativo { get; private set; }

    public static Cofrinho Criar(
        string? nome,
        TitularCofrinho titular,
        string? objetivo,
        decimal saldoInicial,
        decimal meta) => new()
    {
        Nome = ValidarNome(nome),
        Titular = ValidarTitular(titular),
        Objetivo = ValidarObjetivo(objetivo),
        SaldoInicial = Guard.NaoNegativo(saldoInicial, "saldoInicial"),
        Meta = Guard.NaoNegativo(meta, "meta"),
        Ativo = true,
    };

    /// <summary>
    /// D-27: edita nome, titular, objetivo e meta; vale também para cofrinho desativado.
    /// O saldo inicial não muda aqui. Se algum campo for inválido, nada é alterado.
    /// </summary>
    public void Editar(string? nome, TitularCofrinho titular, string? objetivo, decimal meta)
    {
        var novoNome = ValidarNome(nome);
        var novoTitular = ValidarTitular(titular);
        var novoObjetivo = ValidarObjetivo(objetivo);
        var novaMeta = Guard.NaoNegativo(meta, "meta");

        Nome = novoNome;
        Titular = novoTitular;
        Objetivo = novoObjetivo;
        Meta = novaMeta;
    }

    /// <summary>
    /// RF-21 e D-51: saldo inicial vindo da importação da planilha, o único caminho que o altera depois da criação (D-27).
    /// </summary>
    public void InformarSaldoInicial(decimal saldoInicial) =>
        SaldoInicial = Guard.NaoNegativo(saldoInicial, "saldoInicial");

    /// <summary>B-04: desativar mantém o cofrinho e os lançamentos. Desativar de novo não muda nada.</summary>
    public void Desativar() => Ativo = false;

    /// <summary>B-04 e D-67: volta a valer para novos lançamentos, com o mesmo nome. Reativar de novo não muda nada.</summary>
    public void Reativar() => Ativo = true;

    private static string ValidarNome(string? nome) =>
        Guard.TextoObrigatorio(nome, "nome", NomeMaxLength, "O nome do cofrinho");

    private static TitularCofrinho ValidarTitular(TitularCofrinho titular) =>
        Enum.IsDefined(titular)
            ? titular
            : throw new DomainException("titular", "O titular deve ser Ari, Asafe ou Compartilhado.");

    private static string? ValidarObjetivo(string? objetivo)
    {
        var limpo = objetivo?.Trim();
        if (string.IsNullOrEmpty(limpo))
        {
            return null;
        }

        return limpo.Length > ObjetivoMaxLength
            ? throw new DomainException("objetivo", $"O objetivo deve ter no máximo {ObjetivoMaxLength} caracteres.")
            : limpo;
    }
}
