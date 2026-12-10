using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class Cofrinho
{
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
        string nome,
        TitularCofrinho titular,
        string? objetivo,
        decimal saldoInicial,
        decimal meta) => new()
    {
        Nome = nome,
        Titular = titular,
        Objetivo = objetivo,
        SaldoInicial = Guard.NaoNegativo(saldoInicial, "saldoInicial"),
        Meta = Guard.NaoNegativo(meta, "meta"),
        Ativo = true,
    };
}
