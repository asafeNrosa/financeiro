using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

/// <summary>
/// D-11 e PA-12: registro de que a fatura de um cartão em um mês de referência foi paga.
/// Serve só para tirar o alerta da fatura; não muda saldo nenhum.
/// </summary>
public sealed class FaturaPagamento
{
    private FaturaPagamento()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public int CartaoId { get; private set; }

    /// <summary>Primeiro dia do mês, igual à <see cref="Saida.FaturaReferencia"/> (D-09).</summary>
    public DateOnly MesReferencia { get; private set; }

    public DateOnly DataPagamento { get; private set; }

    public static FaturaPagamento Criar(int cartaoId, DateOnly mesReferencia, DateOnly dataPagamento) => new()
    {
        CartaoId = cartaoId,
        MesReferencia = Guard.PrimeiroDiaDoMes(mesReferencia, "mesReferencia"),
        DataPagamento = dataPagamento,
    };

    /// <summary>D-41: pagar de novo a fatura já paga grava a data informada (com a mesma data, nada muda).</summary>
    public void AlterarDataPagamento(DateOnly dataPagamento) => DataPagamento = dataPagamento;
}
