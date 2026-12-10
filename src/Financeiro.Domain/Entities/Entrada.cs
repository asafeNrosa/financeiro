using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class Entrada
{
    private Entrada()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public DateOnly Data { get; private set; }
    public TipoEntrada Tipo { get; private set; }
    public decimal Valor { get; private set; }
    public Pessoa Pessoa { get; private set; }
    public string? Descricao { get; private set; }
    public string? OrigemImportacao { get; private set; }

    public static Entrada Criar(
        DateOnly data,
        TipoEntrada tipo,
        decimal valor,
        Pessoa pessoa,
        string? descricao = null,
        string? origemImportacao = null) => new()
    {
        Data = data,
        Tipo = tipo,
        Valor = Guard.ValorPositivo(valor),
        Pessoa = pessoa,
        Descricao = descricao,
        OrigemImportacao = origemImportacao,
    };
}
