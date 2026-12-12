using ClosedXML.Excel;

namespace Financeiro.Api.Tests.Importacoes;

/// <summary>
/// T-37: monta em memória uma planilha <b>fictícia</b> no layout do D-50 (C-23: nenhuma planilha real no repositório),
/// com as linhas de total e as colunas de fórmula que a importação precisa ignorar.
/// </summary>
internal sealed class PlanilhaFicticia : IDisposable
{
    private readonly XLWorkbook _workbook = new();

    public PlanilhaFicticia()
    {
        Dashboard = _workbook.AddWorksheet("DASHBOARD");
        Cofrinhos = _workbook.AddWorksheet("COFRINHOS");
        Entradas = _workbook.AddWorksheet("ENTRADAS");
        Saidas = _workbook.AddWorksheet("SAÍDAS");

        Dashboard.Cell("C9").Value = 99999;
        Cofrinhos.Cell("B14").Value = "TOTAL GERAL COFRINHOS";
        Cofrinhos.Cell("C14").Value = "Ari";
        Cofrinhos.Cell("E14").FormulaA1 = "SUM(E5:E13)";
        Cofrinhos.Cell("B15").Value = "Abaixo do total";
        Cofrinhos.Cell("C15").Value = "Ari";
        Cofrinhos.Cell("E15").Value = 777;
        Total(Entradas, 20, "TOTAL ENTRADAS");
        Total(Saidas, 67, "TOTAL DESPESAS");
    }

    public IXLWorksheet Dashboard { get; }
    public IXLWorksheet Cofrinhos { get; }
    public IXLWorksheet Entradas { get; }
    public IXLWorksheet Saidas { get; }

    public PlanilhaFicticia SaldosDasContas(XLCellValue ari, XLCellValue asafe)
    {
        Dashboard.Cell("C5").Value = ari;
        Dashboard.Cell("C6").Value = asafe;
        return this;
    }

    public PlanilhaFicticia Cofrinho(
        int linha, string nome, string titular, XLCellValue saldoInicial, XLCellValue meta = default, string? objetivo = null)
    {
        Cofrinhos.Cell(linha, "B").Value = nome;
        Cofrinhos.Cell(linha, "C").Value = titular;
        Cofrinhos.Cell(linha, "D").Value = objetivo;
        Cofrinhos.Cell(linha, "E").Value = saldoInicial;
        Cofrinhos.Cell(linha, "F").FormulaA1 = "1+1";
        Cofrinhos.Cell(linha, "J").Value = meta;
        return this;
    }

    public PlanilhaFicticia Entrada(int linha, string? pessoa, string? descricao, params (int Mes, XLCellValue Valor, string? Forma)[] meses) =>
        Linha(Entradas, linha, pessoa, descricao, meses);

    public PlanilhaFicticia Saida(int linha, string? bloco, string? descricao, params (int Mes, XLCellValue Valor, string? Forma)[] meses) =>
        Linha(Saidas, linha, bloco, descricao, meses);

    public PlanilhaFicticia Movimento(int linha, string tipo, params (int Mes, XLCellValue Valor, string? Cofrinho)[] meses) =>
        Linha(Saidas, linha, "MOV. COFRINHO", tipo, meses);

    public byte[] Salvar()
    {
        // Sem descartar: o ClosedXML volta a ler o último arquivo gravado quando a planilha é salva de novo.
        var stream = new MemoryStream();
        _workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public byte[] SalvarSemAba(string aba)
    {
        _workbook.Worksheet(aba).Delete();
        return Salvar();
    }

    public void Dispose() => _workbook.Dispose();

    /// <summary>Janeiro em D/E, fevereiro em F/G, ..., dezembro em Z/AA; AB é a fórmula do total anual.</summary>
    private PlanilhaFicticia Linha(
        IXLWorksheet aba, int linha, string? grupo, string? descricao, (int Mes, XLCellValue Valor, string? Forma)[] meses)
    {
        aba.Cell(linha, "B").Value = grupo;
        aba.Cell(linha, "C").Value = descricao;
        foreach (var (mes, valor, forma) in meses)
        {
            var coluna = 2 + (mes * 2);
            aba.Cell(linha, coluna).Value = valor;
            aba.Cell(linha, coluna + 1).Value = forma;
        }

        aba.Cell(linha, "AB").FormulaA1 = $"SUM(D{linha},F{linha},Z{linha})";
        return this;
    }

    private static void Total(IXLWorksheet aba, int linha, string rotulo)
    {
        aba.Cell(linha, "B").Value = rotulo;
        aba.Cell(linha, "C").Value = rotulo;
        aba.Cell(linha, "D").Value = 123456;
        aba.Cell(linha, "E").Value = "PIX Ari";
    }
}
