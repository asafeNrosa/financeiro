using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Financeiro.Application.Importacoes;

/// <summary>
/// B-10, D-17 e D-51: gera a chave de origem de cada lançamento da planilha, com mês, categoria, descrição, valor, forma
/// e posição. A posição é a ordem entre linhas iguais da mesma planilha (1ª, 2ª...), então a mesma planilha gera sempre
/// as mesmas chaves, e inserir uma linha não muda as das outras. Uma instância por importação.
/// </summary>
internal sealed class ChavesDeOrigem(int ano)
{
    /// <summary>Separador que não aparece em texto digitado, para "a|b" + "c" não virar a mesma chave de "a" + "b|c".</summary>
    private const char Separador = '\u001F';

    private readonly Dictionary<string, int> _repeticoes = new(StringComparer.Ordinal);

    /// <param name="aba">Nome curto da aba, sem acento.</param>
    public string Gerar(string aba, int mes, string? grupo, string? descricao, decimal valor, string? forma)
    {
        var conteudo = string.Join(
            Separador, ano, mes, aba, grupo, descricao, valor.ToString("0.00", CultureInfo.InvariantCulture), forma);
        var posicao = _repeticoes.GetValueOrDefault(conteudo) + 1;
        _repeticoes[conteudo] = posicao;

        var resumo = SHA256.HashData(Encoding.UTF8.GetBytes($"{conteudo}{Separador}{posicao}"));
        return $"planilha:{ano:0000}-{mes:00}:{aba}:{Convert.ToHexStringLower(resumo)}";
    }
}
