using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class Saida
{
    private Saida()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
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
        // RN-04: a saída paga com cofrinho precisa dizer de qual cofrinho sai o dinheiro.
        CofrinhoId = formaPagamento == FormaPagamento.Cofrinho && cofrinhoId is null
            ? throw new DomainException("cofrinhoId", "Informe o cofrinho usado para pagar a saída.")
            : cofrinhoId,
        Data = data,
        CategoriaId = categoriaId,
        Descricao = descricao,
        Valor = Guard.ValorPositivo(valor),
        FormaPagamento = formaPagamento,
        Pessoa = pessoa,
        CartaoId = cartaoId,
        PessoaCofrinhoCompartilhado = pessoaCofrinhoCompartilhado,
        Vencimento = vencimento,
        Situacao = SituacaoConta.Pendente,
        FaturaReferencia = faturaReferencia,
        FaturaVencimento = faturaVencimento,
        SerieId = serieId,
        NumeroParcela = numeroParcela,
        OrigemImportacao = origemImportacao,
    };

    /// <summary>
    /// RN-04, RN-20 e RF-13: saída paga com um cofrinho. Se o cofrinho for Compartilhado,
    /// exige a pessoa que está pagando (<paramref name="pessoaCofrinhoCompartilhado"/>).
    /// A saída não altera nenhuma conta: só reduz o saldo do cofrinho.
    /// </summary>
    public static Saida CriarPagaComCofrinho(
        DateOnly data,
        int categoriaId,
        string descricao,
        decimal valor,
        Cofrinho cofrinho,
        Pessoa? pessoaCofrinhoCompartilhado = null,
        DateOnly? vencimento = null,
        int? serieId = null,
        int? numeroParcela = null,
        string? origemImportacao = null)
    {
        ArgumentNullException.ThrowIfNull(cofrinho);

        if (cofrinho.Titular == TitularCofrinho.Compartilhado && pessoaCofrinhoCompartilhado is null)
        {
            throw new DomainException(
                "pessoaCofrinhoCompartilhado",
                "Informe qual pessoa está pagando com o cofrinho compartilhado.");
        }

        return Criar(
            data,
            categoriaId,
            descricao,
            valor,
            FormaPagamento.Cofrinho,
            cofrinhoId: cofrinho.Id,
            pessoaCofrinhoCompartilhado: pessoaCofrinhoCompartilhado,
            vencimento: vencimento,
            serieId: serieId,
            numeroParcela: numeroParcela,
            origemImportacao: origemImportacao);
    }

    public const string SoContaFixaPodeSerPagaMessage =
        "Só conta fixa (saída recorrente ou parcelada) pode ser marcada como paga.";
    public const string ContaNoCreditoPagaPelaFaturaMessage =
        "Conta fixa no crédito não é marcada como paga: pague a fatura do cartão.";
    public const string DefinaAFormaDePagamentoMessage =
        "Defina a forma de pagamento da conta antes de marcá-la como paga.";

    /// <summary>
    /// RF-08, RN-17 e D-36: marca a conta fixa como paga em <paramref name="dataPagamento"/>. Muda só a situação e a
    /// data de pagamento, nunca o saldo (D-12, PA-12). Recusa (422) saída avulsa, conta fixa no Crédito (paga pela
    /// fatura, D-11) e forma "A definir" (B-12). Pagar de novo grava a data informada.
    /// </summary>
    public void MarcarComoPaga(DateOnly dataPagamento)
    {
        if (SerieId is null)
        {
            throw new RegraDeNegocioException(SoContaFixaPodeSerPagaMessage);
        }

        if (FormaPagamento == FormaPagamento.Credito)
        {
            throw new RegraDeNegocioException(ContaNoCreditoPagaPelaFaturaMessage);
        }

        if (FormaPagamento == FormaPagamento.ADefinir)
        {
            throw new RegraDeNegocioException(DefinaAFormaDePagamentoMessage);
        }

        Situacao = SituacaoConta.Paga;
        DataPagamento = dataPagamento;
    }

    /// <summary>
    /// B-12 e D-37: recusa (422) a edição de uma conta já paga para a forma "A definir", com a mesma mensagem da B-12;
    /// a conta pendente pode ir para "A definir". Não altera nada.
    /// </summary>
    public void ValidarEdicao(Saida novosDados)
    {
        ArgumentNullException.ThrowIfNull(novosDados);

        if (Situacao == SituacaoConta.Paga && novosDados.FormaPagamento == FormaPagamento.ADefinir)
        {
            throw new RegraDeNegocioException(DefinaAFormaDePagamentoMessage);
        }
    }

    /// <summary>
    /// RF-12 e D-35: edita a saída com os dados de <paramref name="novosDados"/>, uma saída montada por
    /// <see cref="Criar"/> ou <see cref="CriarPagaComCofrinho"/> (que já validaram os valores). Troca data, categoria,
    /// descrição, valor, forma, pessoa, cartão, cofrinho, pessoa do cofrinho, vencimento e fatura; mantém o <c>Id</c>,
    /// o <c>CriadoEm</c>, a situação e a data de pagamento, a série, o número da parcela e a origem da importação.
    /// Antes, aplica <see cref="ValidarEdicao"/> (D-37).
    /// </summary>
    public void Editar(Saida novosDados)
    {
        ValidarEdicao(novosDados);

        Data = novosDados.Data;
        CategoriaId = novosDados.CategoriaId;
        Descricao = novosDados.Descricao;
        Valor = novosDados.Valor;
        FormaPagamento = novosDados.FormaPagamento;
        Pessoa = novosDados.Pessoa;
        CartaoId = novosDados.CartaoId;
        CofrinhoId = novosDados.CofrinhoId;
        PessoaCofrinhoCompartilhado = novosDados.PessoaCofrinhoCompartilhado;
        Vencimento = novosDados.Vencimento;
        FaturaReferencia = novosDados.FaturaReferencia;
        FaturaVencimento = novosDados.FaturaVencimento;
    }
}
