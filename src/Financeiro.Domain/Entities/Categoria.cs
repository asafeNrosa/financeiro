using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

/// <summary>RF-01 e B-05: categoria de lançamento. Desativada, some dos novos lançamentos, mas o histórico fica.</summary>
public sealed class Categoria
{
    public const int NomeMaxLength = 100;

    /// <summary>RN-11 e D-42: Financiamento (3) e Renegociações (4), com os ids fixos da carga inicial (D-25).</summary>
    public static IReadOnlyList<int> IdsDeDivida { get; } = [3, 4];

    private Categoria()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public bool Ativa { get; private set; }

    public static Categoria Criar(string? nome) => new()
    {
        Nome = ValidarNome(nome),
        Ativa = true,
    };

    /// <summary>RF-01: renomear vale também para categoria desativada.</summary>
    public void Renomear(string? nome) => Nome = ValidarNome(nome);

    /// <summary>B-05: desativar não mexe em lançamentos. Desativar de novo não muda nada.</summary>
    public void Desativar() => Ativa = false;

    /// <summary>B-05 e D-67: volta a valer para novos lançamentos, com o mesmo nome. Reativar de novo não muda nada.</summary>
    public void Reativar() => Ativa = true;

    private static string ValidarNome(string? nome) =>
        Guard.TextoObrigatorio(nome, "nome", NomeMaxLength, "O nome da categoria");
}
