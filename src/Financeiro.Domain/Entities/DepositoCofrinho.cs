using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class DepositoCofrinho
{
    private DepositoCofrinho()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public DateOnly Data { get; private set; }
    public decimal Valor { get; private set; }
    public int CofrinhoId { get; private set; }
    public Pessoa ContaOrigem { get; private set; }

    public static DepositoCofrinho Criar(DateOnly data, decimal valor, int cofrinhoId, Pessoa contaOrigem) => new()
    {
        Data = data,
        Valor = Guard.ValorPositivo(valor),
        CofrinhoId = cofrinhoId,
        ContaOrigem = contaOrigem,
    };
}
