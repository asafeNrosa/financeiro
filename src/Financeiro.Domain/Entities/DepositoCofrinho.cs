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
    public string? OrigemImportacao { get; private set; }

    public static DepositoCofrinho Criar(
        DateOnly data, decimal valor, int cofrinhoId, Pessoa contaOrigem, string? origemImportacao = null) => new()
    {
        Data = data,
        Valor = Guard.ValorPositivo(valor),
        CofrinhoId = cofrinhoId,
        ContaOrigem = contaOrigem,
        OrigemImportacao = origemImportacao,
    };

    public const string ContaOrigemObrigatoriaMessage =
        "Informe a conta de origem (Ari ou Asafe) do depósito no cofrinho compartilhado.";

    /// <summary>
    /// RF-10, RF-13, RN-20 e D-38: depósito no <paramref name="cofrinho"/> informado. No Compartilhado, a
    /// <paramref name="contaOrigem"/> é obrigatória; no individual, a origem é a conta do titular (se vier outra, é recusada).
    /// </summary>
    /// <exception cref="DomainException">Valor inválido (D-29) ou conta de origem inválida.</exception>
    public static DepositoCofrinho CriarNoCofrinho(
        DateOnly data, decimal valor, Cofrinho cofrinho, Pessoa? contaOrigem, string? origemImportacao = null)
    {
        ArgumentNullException.ThrowIfNull(cofrinho);
        var valorValidado = Guard.ValorPositivo(valor);

        return Criar(data, valorValidado, cofrinho.Id, ResolverContaOrigem(cofrinho, contaOrigem), origemImportacao);
    }

    /// <summary>
    /// RF-12 e D-39: troca data, valor e conta de origem pelos de <paramref name="novosDados"/>, criado por
    /// <see cref="CriarNoCofrinho"/> (que já validou os valores). Mantém o <c>Id</c>, o <c>CriadoEm</c>, a origem da importação (B-10) e o cofrinho:
    /// o cofrinho não muda na edição (para trocar, exclui-se o depósito e cria-se outro).
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="novosDados"/> é de outro cofrinho.</exception>
    public void Editar(DepositoCofrinho novosDados)
    {
        ArgumentNullException.ThrowIfNull(novosDados);
        if (novosDados.CofrinhoId != CofrinhoId)
        {
            throw new ArgumentException("A edição não muda o cofrinho do depósito.", nameof(novosDados));
        }

        Data = novosDados.Data;
        Valor = novosDados.Valor;
        ContaOrigem = novosDados.ContaOrigem;
    }

    private static Pessoa ResolverContaOrigem(Cofrinho cofrinho, Pessoa? contaOrigem)
    {
        if (contaOrigem is not null && !Enum.IsDefined(contaOrigem.Value))
        {
            throw new DomainException("contaOrigem", "A conta de origem deve ser Ari ou Asafe.");
        }

        if (cofrinho.Titular == TitularCofrinho.Compartilhado)
        {
            return contaOrigem ?? throw new DomainException("contaOrigem", ContaOrigemObrigatoriaMessage);
        }

        var titular = cofrinho.Titular == TitularCofrinho.Ari ? Pessoa.Ari : Pessoa.Asafe;
        if (contaOrigem is not null && contaOrigem != titular)
        {
            throw new DomainException(
                "contaOrigem",
                $"O cofrinho \"{cofrinho.Nome}\" é de {titular}: o depósito sai da conta de {titular}.");
        }

        return titular;
    }
}
