namespace Financeiro.Application.Importacoes;

/// <summary>Junta o relatório de uma aba durante a importação (RF-21, D-49, D-53).</summary>
internal sealed class RelatorioDaAba(string aba)
{
    private readonly List<LinhaImportadaResponse> _importadas = [];
    private readonly List<LinhaImportadaResponse> _jaImportadas = [];
    private readonly List<LinhaDivergenteResponse> _divergentes = [];
    private readonly List<LinhaIgnoradaResponse> _ignoradas = [];
    private readonly List<string> _avisos = [];
    private int _lidas;

    /// <summary>Contada à parte, antes de saber o destino da célula, para a soma das situações poder ser conferida.</summary>
    public void Lida() => _lidas++;

    public void Registrar(int linha, CelulaDeValor celula, int? mes, string? descricao, ResultadoDaCelula resultado)
    {
        if (resultado.Divergencia is { } divergencia)
        {
            _divergentes.Add(new LinhaDivergenteResponse(
                linha, celula.Endereco, mes, descricao,
                divergencia.ValorGravado, celula.Numero, divergencia.ContaGravada, divergencia.ContaDaPlanilha));
            return;
        }

        (resultado.Gravou ? _importadas : _jaImportadas)
            .Add(new LinhaImportadaResponse(linha, celula.Endereco, mes, descricao, celula.Numero));
    }

    public void Ignorada(int linha, CelulaDeValor celula, int? mes, string? descricao, string motivo) =>
        _ignoradas.Add(new LinhaIgnoradaResponse(linha, celula.Endereco, mes, descricao, celula.Texto, motivo));

    public void Avisar(string aviso) => _avisos.Add(aviso);

    public RelatorioDaAbaResponse ParaResponse() =>
        new(aba, _lidas, _importadas, _jaImportadas, _divergentes, _ignoradas, _avisos);
}
