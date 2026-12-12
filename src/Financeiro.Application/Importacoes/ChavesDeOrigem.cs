using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Financeiro.Application.Importacoes;

/// <summary>
/// B-10, D-17 e D-53: a chave de origem de um lançamento da planilha é uma base (ano, mês, aba, grupo e descrição) mais
/// uma posição, que separa as linhas com a mesma base. O valor e a forma ficam de fora: se mudarem na planilha, a linha
/// continua a mesma.
/// </summary>
internal static class ChavesDeOrigem
{
    /// <summary>Separador que não aparece em texto digitado, para "a|b" + "c" não virar a mesma chave de "a" + "b|c".</summary>
    private const char Separador = '\u001F';

    private const char SeparadorDePartes = ':';

    /// <summary>Partes da chave: planilha, ano e mês, aba, resumo e posição. A da T-37 não tinha a posição à parte.</summary>
    private const int Partes = 5;

    /// <summary>Como começa a chave de todo lançamento importado da planilha do <paramref name="ano"/>.</summary>
    public static string Prefixo(int ano) => $"planilha:{ano:0000}-";

    /// <param name="aba">Nome curto da aba, sem acento.</param>
    public static string Base(int ano, int mes, string aba, string? grupo, string? descricao)
    {
        var conteudo = string.Join(Separador, ano, mes, aba, grupo, descricao);
        var resumo = SHA256.HashData(Encoding.UTF8.GetBytes(conteudo));
        return $"{Prefixo(ano)}{mes:00}:{aba}:{Convert.ToHexStringLower(resumo)}";
    }

    public static string Montar(string baseDaChave, int posicao) =>
        string.Create(CultureInfo.InvariantCulture, $"{baseDaChave}{SeparadorDePartes}{posicao}");

    /// <summary>Separa a base e a posição. Devolve <c>false</c> para a chave no formato da T-37 (D-53).</summary>
    public static bool TentarSeparar(string chave, out string baseDaChave, out int posicao)
    {
        var corte = chave.LastIndexOf(SeparadorDePartes);
        baseDaChave = corte < 0 ? chave : chave[..corte];
        posicao = 0;
        return chave.Split(SeparadorDePartes).Length == Partes
            && int.TryParse(chave.AsSpan(corte + 1), NumberStyles.None, CultureInfo.InvariantCulture, out posicao);
    }
}
