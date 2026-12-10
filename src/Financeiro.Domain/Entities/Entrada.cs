using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

/// <summary>
/// RF-09: entrada lançada à mão, sem recorrência (PA-06). Vai para a conta da pessoa informada,
/// que em VR e VT é a dona do benefício (RN-14). Regras do cadastro no D-30.
/// </summary>
public sealed class Entrada
{
    public const int DescricaoMaxLength = 200;

    private Entrada()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public DateOnly Data { get; private set; }
    public TipoEntrada Tipo { get; private set; }
    public decimal Valor { get; private set; }
    public Pessoa Pessoa { get; private set; }
    public string? Descricao { get; private set; }
    public string? OrigemImportacao { get; private set; }

    public static Entrada Criar(
        DateOnly data,
        TipoEntrada tipo,
        decimal valor,
        Pessoa pessoa,
        string? descricao = null,
        string? origemImportacao = null) => new()
    {
        Data = data,
        Tipo = ValidarTipo(tipo),
        Valor = Guard.ValorPositivo(valor),
        Pessoa = ValidarPessoa(pessoa),
        Descricao = ValidarDescricao(descricao),
        OrigemImportacao = origemImportacao,
    };

    /// <summary>
    /// D-30: edita data, tipo, valor, pessoa e descrição. A origem da importação não muda (B-10).
    /// Se algum campo for inválido, nada é alterado.
    /// </summary>
    public void Editar(DateOnly data, TipoEntrada tipo, decimal valor, Pessoa pessoa, string? descricao)
    {
        var novoTipo = ValidarTipo(tipo);
        var novoValor = Guard.ValorPositivo(valor);
        var novaPessoa = ValidarPessoa(pessoa);
        var novaDescricao = ValidarDescricao(descricao);

        Data = data;
        Tipo = novoTipo;
        Valor = novoValor;
        Pessoa = novaPessoa;
        Descricao = novaDescricao;
    }

    private static TipoEntrada ValidarTipo(TipoEntrada tipo) =>
        Enum.IsDefined(tipo)
            ? tipo
            : throw new DomainException("tipo", "O tipo da entrada não existe.");

    private static Pessoa ValidarPessoa(Pessoa pessoa) =>
        Enum.IsDefined(pessoa)
            ? pessoa
            : throw new DomainException("pessoa", "A pessoa deve ser Ari ou Asafe.");

    private static string? ValidarDescricao(string? descricao) =>
        Guard.TextoOpcional(descricao, "descricao", DescricaoMaxLength, "A descrição");
}
