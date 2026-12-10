using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

/// <summary>
/// RF-05: cartão de crédito de uma pessoa, com dia de fechamento e de vencimento da fatura.
/// Sem os dois dias, vale a compatibilidade da RN-08 (D-10). Regras do cadastro no D-28.
/// </summary>
public sealed class Cartao
{
    public const int NomeMaxLength = 100;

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

    /// <summary>Dias de fechamento e vencimento aceitam 1 a 31, e vêm os dois juntos ou nenhum (RF-05, D-28).</summary>
    public static Cartao Criar(string? nome, Pessoa pessoa, int? diaFechamento, int? diaVencimento)
    {
        var (fechamento, vencimento) = ValidarDias(diaFechamento, diaVencimento);
        return new Cartao
        {
            Nome = ValidarNome(nome),
            Pessoa = ValidarPessoa(pessoa),
            DiaFechamento = fechamento,
            DiaVencimento = vencimento,
            Ativo = true,
        };
    }

    /// <summary>
    /// D-28: edita nome, pessoa e dias. Os dias novos valem só para as compras lançadas depois,
    /// porque cada compra guarda a fatura calculada no lançamento (D-09, B-13). Se algum campo for inválido, nada é alterado.
    /// </summary>
    public void Editar(string? nome, Pessoa pessoa, int? diaFechamento, int? diaVencimento)
    {
        var (fechamento, vencimento) = ValidarDias(diaFechamento, diaVencimento);
        var novoNome = ValidarNome(nome);
        var novaPessoa = ValidarPessoa(pessoa);

        Nome = novoNome;
        Pessoa = novaPessoa;
        DiaFechamento = fechamento;
        DiaVencimento = vencimento;
    }

    private static string ValidarNome(string? nome) =>
        Guard.TextoObrigatorio(nome, "nome", NomeMaxLength, "O nome do cartão");

    private static Pessoa ValidarPessoa(Pessoa pessoa) =>
        Enum.IsDefined(pessoa)
            ? pessoa
            : throw new DomainException("pessoa", "A pessoa deve ser Ari ou Asafe.");

    /// <summary>D-28: cada dia de 1 a 31; os dois juntos ou nenhum (sem dias, compatibilidade da RN-08).</summary>
    private static (int? Fechamento, int? Vencimento) ValidarDias(int? diaFechamento, int? diaVencimento)
    {
        var fechamento = Guard.DiaDoMes(diaFechamento, "diaFechamento");
        var vencimento = Guard.DiaDoMes(diaVencimento, "diaVencimento");

        if (fechamento is not null && vencimento is null)
        {
            throw new DomainException("diaVencimento", "Informe o dia de vencimento junto com o de fechamento, ou deixe os dois em branco.");
        }

        if (fechamento is null && vencimento is not null)
        {
            throw new DomainException("diaFechamento", "Informe o dia de fechamento junto com o de vencimento, ou deixe os dois em branco.");
        }

        return (fechamento, vencimento);
    }
}
