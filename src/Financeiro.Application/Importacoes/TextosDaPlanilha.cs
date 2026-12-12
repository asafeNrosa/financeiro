using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Importacoes;

/// <summary>Uma "Forma PGTO / Conta" que não é cofrinho: a forma do sistema e a pessoa, se houver (RF-02, RN-01).</summary>
internal sealed record FormaDaPlanilha(FormaPagamento Forma, Pessoa? Pessoa);

/// <summary>RF-21, D-50 e D-51: como os textos da planilha viram os valores do sistema.</summary>
internal static partial class TextosDaPlanilha
{
    public const string BlocoOutros = "OUTROS";
    public const string MovimentoDeCofrinho = "MOV. COFRINHO";
    public const string Aporte = "Aporte (Guardar)";
    public const string Resgate = "Resgate (Usar)";
    public const string CategoriaExtras = "Extras";

    /// <summary>D-25: maiúsculas e acentos não diferenciam nomes, como na collation do banco.</summary>
    public static readonly StringComparer Comparador =
        CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    public static readonly IReadOnlyDictionary<string, Pessoa> Pessoas =
        Enum.GetValues<Pessoa>().ToDictionary(p => p.ToString(), Comparador);

    public static readonly IReadOnlyDictionary<string, TitularCofrinho> Titulares =
        Enum.GetValues<TitularCofrinho>().ToDictionary(t => t.ToString(), Comparador);

    /// <summary>RF-01, D-50 e D-52: blocos de SAÍDAS que têm outro nome no sistema.</summary>
    public static readonly IReadOnlyDictionary<string, string> AliasDeCategoria =
        new Dictionary<string, string>(Comparador)
        {
            ["PREVIDÊNCIA"] = "Previdência & Seguros",
            ["ABASTECIMENTOS"] = "Veículos",
            ["MERCADO"] = "Alimentação",
        };

    /// <summary>D-50: blocos que indicam o cartão, e não a categoria; os itens vão para Extras.</summary>
    public static readonly IReadOnlySet<string> BlocosDeCartao =
        new HashSet<string>(["CARTÃO ARI", "CARTÃO ASAFE"], Comparador);

    public static readonly IReadOnlyDictionary<string, FormaDaPlanilha> Formas = CriarFormas();

    /// <summary>D-53: o texto que a planilha usa para a forma; cofrinho não entra aqui.</summary>
    public static string NomeDaForma(FormaPagamento forma, Pessoa? pessoa) =>
        Formas.FirstOrDefault(f => f.Value.Forma == forma && (f.Value.Pessoa is null || f.Value.Pessoa == pessoa)).Key
        ?? forma.ToString();

    /// <summary>D-50: nome do cartão genérico da pessoa, igual ao da forma na planilha.</summary>
    public static string NomeDoCartao(Pessoa pessoa) => $"Crédito {pessoa}";

    /// <summary>
    /// RF-09 e D-51: tipo da entrada pela forma (VR e VT, RN-14) e, depois, pelas palavras da descrição.
    /// O que não casar é <see cref="TipoEntrada.Outros"/>.
    /// </summary>
    public static TipoEntrada TipoDaEntrada(string descricao, FormaPagamento? forma)
    {
        if (forma == FormaPagamento.Vr)
        {
            return TipoEntrada.Vr;
        }

        if (forma == FormaPagamento.Vt)
        {
            return TipoEntrada.Vt;
        }

        var palavras = Palavras(descricao);
        bool Tem(params string[] opcoes) => opcoes.Any(palavras.Contains);

        // Antes de "salário": "13º salário" não é salário fixo.
        if (Tem("13", "13o", "decimo"))
        {
            return Tem("1", "1a", "primeira") ? TipoEntrada.PrimeiraParcela13
                : Tem("2", "2a", "segunda") ? TipoEntrada.SegundaParcela13
                : TipoEntrada.Outros;
        }

        if (Tem("vr") || (Tem("vale") && Tem("refeicao", "alimentacao")))
        {
            return TipoEntrada.Vr;
        }

        if (Tem("vt") || (Tem("vale") && Tem("transporte")))
        {
            return TipoEntrada.Vt;
        }

        return Tem("salario") ? TipoEntrada.SalarioFixo
            : Tem("comissao", "comissoes") ? TipoEntrada.Comissao
            : Tem("vale") ? TipoEntrada.Vale
            : TipoEntrada.Outros;
    }

    private static Dictionary<string, FormaDaPlanilha> CriarFormas()
    {
        var formas = new Dictionary<string, FormaDaPlanilha>(Comparador)
        {
            ["Dinheiro"] = new(FormaPagamento.Dinheiro, null),
            ["Boleto / Débito Auto"] = new(FormaPagamento.BoletoDebitoAuto, null),
            ["A definir"] = new(FormaPagamento.ADefinir, null),
        };
        foreach (var pessoa in Enum.GetValues<Pessoa>())
        {
            formas[$"PIX {pessoa}"] = new(FormaPagamento.Pix, pessoa);
            formas[$"Débito {pessoa}"] = new(FormaPagamento.Debito, pessoa);
            formas[$"Crédito {pessoa}"] = new(FormaPagamento.Credito, pessoa);
            formas[$"VR {pessoa}"] = new(FormaPagamento.Vr, pessoa);
            formas[$"VT {pessoa}"] = new(FormaPagamento.Vt, pessoa);
        }

        return formas;
    }

    /// <summary>Palavras em minúsculas e sem acento; "1ª" vira "1a" e "13º" vira "13o".</summary>
    private static HashSet<string> Palavras(string texto)
    {
        var semAcento = texto
            .Normalize(NormalizationForm.FormKD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return PalavraRegex()
            .Matches(string.Concat(semAcento).ToLowerInvariant())
            .Select(m => m.Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex PalavraRegex();
}
