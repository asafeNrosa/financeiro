using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class Cartao
{
    private Cartao()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public Pessoa Pessoa { get; private set; }
    public int? DiaFechamento { get; private set; }
    public int? DiaVencimento { get; private set; }
    public bool Ativo { get; private set; }

    /// <summary>Dias de fechamento e vencimento aceitam 1 a 31 ou nulo (RF-05).</summary>
    public static Cartao Criar(string nome, Pessoa pessoa, int? diaFechamento, int? diaVencimento) => new()
    {
        Nome = nome,
        Pessoa = pessoa,
        DiaFechamento = Guard.DiaDoMes(diaFechamento, "diaFechamento"),
        DiaVencimento = Guard.DiaDoMes(diaVencimento, "diaVencimento"),
        Ativo = true,
    };
}
