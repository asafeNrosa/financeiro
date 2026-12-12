using System.Globalization;
using ClosedXML.Excel;
using Financeiro.Application.Errors;
using Financeiro.Application.Importacoes;

namespace Financeiro.Infrastructure.Planilhas;

/// <summary>
/// D-49 e D-50: lê com o ClosedXML a planilha no layout da versão v5, por posição fixa. Só este arquivo conhece a
/// biblioteca e o layout; as regras ficam no <see cref="ImportacaoService"/>.
/// </summary>
internal sealed class ClosedXmlPlanilhaReader : IPlanilhaReader
{
    public const string NaoEhXlsxMessage = "O arquivo não é uma planilha .xlsx válida.";

    private const string AbaDashboard = "DASHBOARD";
    private const string AbaCofrinhos = "COFRINHOS";
    private const string AbaEntradas = "ENTRADAS";
    private const string AbaSaidas = "SAÍDAS";

    /// <summary>Coluna D: valor de janeiro. Cada mês ocupa duas colunas, até AA.</summary>
    private const int PrimeiraColunaDeMes = 4;

    /// <summary>D-25: maiúsculas e acentos não diferenciam o nome da aba.</summary>
    private static readonly StringComparer Comparador =
        CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    public PlanilhaLida Ler(Stream arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);

        using var workbook = Abrir(arquivo);
        var abas = new Dictionary<string, IXLWorksheet>(Comparador);
        foreach (var aba in workbook.Worksheets)
        {
            abas.TryAdd(aba.Name.Trim(), aba);
        }

        var faltando = new[] { AbaDashboard, AbaCofrinhos, AbaEntradas, AbaSaidas }.Where(a => !abas.ContainsKey(a)).ToList();
        if (faltando.Count > 0)
        {
            throw new ValidationException("arquivo", $"A planilha não tem a(s) aba(s): {string.Join(", ", faltando)}.");
        }

        var dashboard = abas[AbaDashboard];
        return new PlanilhaLida(
            Valor(dashboard.Cell("C5")),
            Valor(dashboard.Cell("C6")),
            LerCofrinhos(abas[AbaCofrinhos]),
            LerMeses(abas[AbaEntradas], 4, 19),
            LerMeses(abas[AbaSaidas], 4, 66),
            LerMeses(abas[AbaSaidas], 70, 79));
    }

    private static XLWorkbook Abrir(Stream arquivo)
    {
        try
        {
            return new XLWorkbook(arquivo);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // O arquivo vem de fora, e a biblioteca lança exceções de vários tipos conforme o defeito dele.
            throw new ValidationException("arquivo", NaoEhXlsxMessage);
        }
    }

    private static List<LinhaDeCofrinho> LerCofrinhos(IXLWorksheet aba) =>
        Enumerable.Range(5, 9)
            .Select(linha => new LinhaDeCofrinho(
                linha,
                Texto(aba.Cell(linha, "B")),
                Texto(aba.Cell(linha, "C")),
                Texto(aba.Cell(linha, "D")),
                Valor(aba.Cell(linha, "E")),
                Valor(aba.Cell(linha, "J"))))
            .ToList();

    private static List<LinhaMensal> LerMeses(IXLWorksheet aba, int primeiraLinha, int ultimaLinha) =>
        Enumerable.Range(primeiraLinha, ultimaLinha - primeiraLinha + 1)
            .Select(linha => new LinhaMensal(
                linha,
                Texto(PrimeiraDaMescla(aba.Cell(linha, "B"))),
                Texto(aba.Cell(linha, "C")),
                Enumerable.Range(1, 12)
                    .Select(mes =>
                    {
                        var coluna = PrimeiraColunaDeMes + ((mes - 1) * 2);
                        return new CelulaDoMes(mes, Valor(aba.Cell(linha, coluna)), Texto(aba.Cell(linha, coluna + 1)));
                    })
                    .ToList()))
            .ToList();

    /// <summary>D-51: o bloco pode estar numa célula mesclada; só a primeira dela guarda o texto.</summary>
    private static IXLCell PrimeiraDaMescla(IXLCell celula) => celula.MergedRange()?.FirstCell() ?? celula;

    /// <summary>Texto sem espaços nas pontas; vazio vira nulo. Em fórmula, vale o último resultado gravado.</summary>
    private static string? Texto(IXLCell celula)
    {
        var texto = Conteudo(celula).ToString(CultureInfo.InvariantCulture).Trim();
        return texto.Length == 0 ? null : texto;
    }

    private static CelulaDeValor Valor(IXLCell celula)
    {
        var endereco = celula.Address.ToString()!;
        var texto = Texto(celula);
        if (celula.HasFormula)
        {
            return new CelulaDeValor(endereco, TipoDeCelula.Formula, 0m, texto);
        }

        if (texto is null)
        {
            return new CelulaDeValor(endereco, TipoDeCelula.Vazia, 0m, null);
        }

        // C-10: o Excel guarda o número em ponto flutuante; aqui ele vira decimal, com até 15 dígitos significativos.
        return celula.Value is { IsNumber: true } valor && Math.Abs(valor.GetNumber()) < (double)decimal.MaxValue
            ? new CelulaDeValor(endereco, TipoDeCelula.Numero, (decimal)valor.GetNumber(), texto)
            : new CelulaDeValor(endereco, TipoDeCelula.NaoNumerica, 0m, texto);
    }

    private static XLCellValue Conteudo(IXLCell celula) => celula.HasFormula ? celula.CachedValue : celula.Value;
}
