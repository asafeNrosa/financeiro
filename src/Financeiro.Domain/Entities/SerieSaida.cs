using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class SerieSaida
{
    private SerieSaida()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public TipoSerie Tipo { get; private set; }
    public string Descricao { get; private set; } = string.Empty;
    public int CategoriaId { get; private set; }
    public decimal Valor { get; private set; }
    public FormaPagamento Forma { get; private set; }
    public Pessoa? Pessoa { get; private set; }
    public int? CartaoId { get; private set; }
    public int DiaVencimento { get; private set; }
    public DateOnly DataInicio { get; private set; }
    public DateOnly? DataFim { get; private set; }
    public int? TotalParcelas { get; private set; }
    public bool Ativa { get; private set; }

    public static SerieSaida Criar(
        TipoSerie tipo,
        string descricao,
        int categoriaId,
        decimal valor,
        FormaPagamento forma,
        Pessoa? pessoa,
        int? cartaoId,
        int diaVencimento,
        DateOnly dataInicio,
        DateOnly? dataFim = null,
        int? totalParcelas = null) => new()
    {
        Tipo = tipo,
        Descricao = descricao,
        CategoriaId = categoriaId,
        Valor = Guard.ValorPositivo(valor),
        Forma = forma,
        Pessoa = pessoa,
        CartaoId = cartaoId,
        DiaVencimento = Guard.DiaDoMes(diaVencimento, "diaVencimento")!.Value,
        DataInicio = dataInicio,
        DataFim = dataFim,
        TotalParcelas = totalParcelas,
        Ativa = true,
    };
}
