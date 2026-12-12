namespace Financeiro.Application.Importacoes;

/// <summary>Junta o relatório de uma aba durante a importação (RF-21, D-49).</summary>
internal sealed class RelatorioDaAba(string aba)
{
    private readonly List<LinhaImportadaResponse> _importadas = [];
    private readonly List<LinhaIgnoradaResponse> _ignoradas = [];
    private readonly List<string> _avisos = [];

    public void Importada(int linha, CelulaDeValor celula, int? mes, string? descricao) =>
        _importadas.Add(new LinhaImportadaResponse(linha, celula.Endereco, mes, descricao, celula.Numero));

    public void Ignorada(int linha, CelulaDeValor celula, int? mes, string? descricao, string motivo) =>
        _ignoradas.Add(new LinhaIgnoradaResponse(linha, celula.Endereco, mes, descricao, celula.Texto, motivo));

    public void Avisar(string aviso) => _avisos.Add(aviso);

    public RelatorioDaAbaResponse ParaResponse() => new(aba, _importadas, _ignoradas, _avisos);
}
