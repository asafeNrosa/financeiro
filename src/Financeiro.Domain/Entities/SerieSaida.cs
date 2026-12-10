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
    public int? CofrinhoId { get; private set; }
    public Pessoa? PessoaCofrinhoCompartilhado { get; private set; }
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
        int? totalParcelas = null,
        int? cofrinhoId = null,
        Pessoa? pessoaCofrinhoCompartilhado = null) => new()
    {
        // RN-04 e D-34: a série paga com cofrinho precisa dizer de qual cofrinho sai o dinheiro.
        CofrinhoId = forma == FormaPagamento.Cofrinho && cofrinhoId is null
            ? throw new DomainException("cofrinhoId", "Informe o cofrinho usado para pagar a saída.")
            : cofrinhoId,
        PessoaCofrinhoCompartilhado = pessoaCofrinhoCompartilhado,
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

    /// <summary>
    /// D-34, RN-04, RN-20 e RF-13: série paga com um cofrinho, no mesmo molde de <see cref="Saida.CriarPagaComCofrinho"/>.
    /// Se o cofrinho for Compartilhado, exige a pessoa que está pagando (<paramref name="pessoaCofrinhoCompartilhado"/>).
    /// </summary>
    public static SerieSaida CriarPagaComCofrinho(
        TipoSerie tipo,
        string descricao,
        int categoriaId,
        decimal valor,
        Cofrinho cofrinho,
        Pessoa? pessoaCofrinhoCompartilhado,
        int diaVencimento,
        DateOnly dataInicio,
        DateOnly? dataFim = null,
        int? totalParcelas = null)
    {
        ArgumentNullException.ThrowIfNull(cofrinho);

        if (cofrinho.Titular == TitularCofrinho.Compartilhado && pessoaCofrinhoCompartilhado is null)
        {
            throw new DomainException(
                "pessoaCofrinhoCompartilhado",
                "Informe qual pessoa está pagando com o cofrinho compartilhado.");
        }

        return Criar(
            tipo,
            descricao,
            categoriaId,
            valor,
            FormaPagamento.Cofrinho,
            pessoa: null,
            cartaoId: null,
            diaVencimento,
            dataInicio,
            dataFim,
            totalParcelas,
            cofrinho.Id,
            pessoaCofrinhoCompartilhado);
    }
}
