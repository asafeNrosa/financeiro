using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class Saida
{
    private Saida()
    {
    }

    public int Id { get; private set; }
    public DateTime CriadoEm { get; private set; }
    public DateOnly Data { get; private set; }
    public int CategoriaId { get; private set; }
    public string Descricao { get; private set; } = string.Empty;
    public decimal Valor { get; private set; }
    public FormaPagamento FormaPagamento { get; private set; }
    public Pessoa? Pessoa { get; private set; }
    public int? CartaoId { get; private set; }
    public int? CofrinhoId { get; private set; }
    public Pessoa? PessoaCofrinhoCompartilhado { get; private set; }
    public DateOnly? Vencimento { get; private set; }
    public SituacaoConta Situacao { get; private set; }
    public DateOnly? DataPagamento { get; private set; }
    public DateOnly? FaturaReferencia { get; private set; }
    public DateOnly? FaturaVencimento { get; private set; }
    public int? SerieId { get; private set; }
    public int? NumeroParcela { get; private set; }
    public string? OrigemImportacao { get; private set; }

    public static Saida Criar(
        DateOnly data,
        int categoriaId,
        string descricao,
        decimal valor,
        FormaPagamento formaPagamento,
        Pessoa? pessoa = null,
        int? cartaoId = null,
        int? cofrinhoId = null,
        Pessoa? pessoaCofrinhoCompartilhado = null,
        DateOnly? vencimento = null,
        DateOnly? faturaReferencia = null,
        DateOnly? faturaVencimento = null,
        int? serieId = null,
        int? numeroParcela = null,
        string? origemImportacao = null) => new()
    {
        CriadoEm = DateTime.UtcNow,
        Data = data,
        CategoriaId = categoriaId,
        Descricao = descricao,
        Valor = Guard.ValorPositivo(valor),
        FormaPagamento = formaPagamento,
        Pessoa = pessoa,
        CartaoId = cartaoId,
        CofrinhoId = cofrinhoId,
        PessoaCofrinhoCompartilhado = pessoaCofrinhoCompartilhado,
        Vencimento = vencimento,
        Situacao = SituacaoConta.Pendente,
        FaturaReferencia = faturaReferencia,
        FaturaVencimento = faturaVencimento,
        SerieId = serieId,
        NumeroParcela = numeroParcela,
        OrigemImportacao = origemImportacao,
    };
}
