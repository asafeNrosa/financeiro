namespace Financeiro.Application.Importacoes;

/// <summary>Pedido do <c>POST /importacao</c> (D-49): o ano da planilha e o arquivo enviado.</summary>
public sealed record ImportacaoRequest(int? Ano, Stream? Arquivo, long TamanhoDoArquivo);

/// <summary>Relatório da importação (RF-21, D-49).</summary>
/// <param name="Avisos">O que vale para a planilha inteira, como a falta de transferências.</param>
public sealed record ImportacaoResponse(
    int Ano,
    int TotalImportadas,
    int TotalIgnoradas,
    IReadOnlyList<RelatorioDaAbaResponse> Abas,
    IReadOnlyList<string> Avisos);

/// <summary>O que entrou e o que não entrou de uma aba.</summary>
/// <param name="Avisos">Cadastros criados e mudanças de categoria, cartão ou saldo.</param>
public sealed record RelatorioDaAbaResponse(
    string Aba,
    IReadOnlyList<LinhaImportadaResponse> Importadas,
    IReadOnlyList<LinhaIgnoradaResponse> Ignoradas,
    IReadOnlyList<string> Avisos);

/// <summary>Uma célula de valor importada (ou a linha do cofrinho).</summary>
/// <param name="Mes">Nulo em saldo inicial e cofrinho.</param>
public sealed record LinhaImportadaResponse(int Linha, string Celula, int? Mes, string? Descricao, decimal Valor);

/// <summary>Uma célula de valor que não entrou, com o motivo (B-09).</summary>
/// <param name="Valor">O conteúdo da célula como texto, porque pode não ser um número.</param>
public sealed record LinhaIgnoradaResponse(
    int Linha, string Celula, int? Mes, string? Descricao, string? Valor, string Motivo);
