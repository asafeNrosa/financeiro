namespace Financeiro.Application.Importacoes;

/// <summary>Pedido do <c>POST /importacao</c> (D-49): o ano da planilha e o arquivo enviado.</summary>
public sealed record ImportacaoRequest(int? Ano, Stream? Arquivo, long TamanhoDoArquivo);

/// <summary>Relatório da importação (RF-21, D-49, D-53). As lidas são a soma das outras quatro contagens.</summary>
/// <param name="Avisos">O que vale para a planilha inteira, como a falta de transferências.</param>
public sealed record ImportacaoResponse(
    int Ano,
    int TotalLidas,
    int TotalImportadas,
    int TotalJaImportadas,
    int TotalDivergentes,
    int TotalIgnoradas,
    IReadOnlyList<RelatorioDaAbaResponse> Abas,
    IReadOnlyList<string> Avisos);

/// <summary>O que entrou e o que não entrou de uma aba.</summary>
/// <param name="JaImportadas">O que já estava gravado igual; nada foi gravado de novo (B-10).</param>
/// <param name="Divergentes">O que já estava gravado com outro valor ou conta; nada foi alterado (D-53).</param>
/// <param name="Avisos">Cadastros criados e mudanças de categoria, cartão ou saldo.</param>
public sealed record RelatorioDaAbaResponse(
    string Aba,
    int Lidas,
    IReadOnlyList<LinhaImportadaResponse> Importadas,
    IReadOnlyList<LinhaImportadaResponse> JaImportadas,
    IReadOnlyList<LinhaDivergenteResponse> Divergentes,
    IReadOnlyList<LinhaIgnoradaResponse> Ignoradas,
    IReadOnlyList<string> Avisos);

/// <summary>Uma célula de valor importada (ou a linha do cofrinho).</summary>
/// <param name="Mes">Nulo em saldo inicial e cofrinho.</param>
public sealed record LinhaImportadaResponse(int Linha, string Celula, int? Mes, string? Descricao, decimal Valor);

/// <summary>D-53: uma célula já importada cujo lançamento está diferente dela. A pessoa decide qual vale e corrige pelo app.</summary>
/// <param name="ContaGravada">Forma, conta ou cofrinho do lançamento, com os nomes que a planilha usa.</param>
/// <param name="ContaDaPlanilha">O texto da planilha; nulo se a célula está vazia.</param>
public sealed record LinhaDivergenteResponse(
    int Linha,
    string Celula,
    int? Mes,
    string? Descricao,
    decimal ValorGravado,
    decimal ValorDaPlanilha,
    string ContaGravada,
    string? ContaDaPlanilha);

/// <summary>Uma célula de valor que não entrou, com o motivo (B-09).</summary>
/// <param name="Valor">O conteúdo da célula como texto, porque pode não ser um número.</param>
public sealed record LinhaIgnoradaResponse(
    int Linha, string Celula, int? Mes, string? Descricao, string? Valor, string Motivo);
