namespace Financeiro.Application.Importacoes;

/// <summary>
/// B-10 e D-53: diz, para cada célula de valor da planilha, qual lançamento já gravado por uma importação anterior
/// corresponde a ela. Entre as células e os lançamentos com a mesma base da chave, casa primeiro os pares mais parecidos;
/// assim, uma linha inserida no meio não é confundida com a vizinha.
/// </summary>
/// <typeparam name="T">O lançamento gravado.</typeparam>
internal sealed class LancamentosGravados<T>
    where T : class
{
    // Ordem de importância: a mesma conta vale mais que o mesmo valor e a mesma posição juntos (D-53).
    private const int PesoDaConta = 4;
    private const int PesoDoValor = 2;
    private const int PesoDaPosicao = 1;

    private readonly int _ano;
    private readonly string _aba;
    private readonly Dictionary<(int Linha, int Mes), T> _porCelula = [];
    private readonly Dictionary<string, HashSet<int>> _posicoesUsadas = new(StringComparer.Ordinal);

    /// <param name="aba">Nome curto da aba, o mesmo das chaves.</param>
    /// <param name="gravados">Lançamentos do ano, com a chave já no formato do D-53.</param>
    public LancamentosGravados(
        int ano,
        string aba,
        IReadOnlyList<LinhaMensal> linhas,
        IEnumerable<(string Chave, T Lancamento)> gravados,
        Func<LinhaMensal, CelulaDoMes, T, bool> mesmaConta,
        Func<CelulaDeValor, T, bool> mesmoValor)
    {
        _ano = ano;
        _aba = aba;

        var gravadosPorBase = new Dictionary<string, List<(int Posicao, T Lancamento)>>(StringComparer.Ordinal);
        foreach (var (chave, lancamento) in gravados)
        {
            if (!ChavesDeOrigem.TentarSeparar(chave, out var baseDaChave, out var posicao))
            {
                throw new ArgumentException("Chave de origem em formato desconhecido.", nameof(gravados));
            }

            PosicoesDe(baseDaChave).Add(posicao);
            if (!gravadosPorBase.TryGetValue(baseDaChave, out var lista))
            {
                gravadosPorBase.Add(baseDaChave, lista = []);
            }

            lista.Add((posicao, lancamento));
        }

        // Células inválidas também participam: o lançamento delas não pode sobrar para outra linha.
        var celulas =
            from linha in linhas
            from mes in linha.Meses
            where !mes.Valor.SemValor
            group (Linha: linha, Mes: mes) by BaseDe(linha, mes);

        foreach (var grupo in celulas)
        {
            if (!gravadosPorBase.TryGetValue(grupo.Key, out var candidatos))
            {
                continue;
            }

            // OrderByDescending é estável: no empate, vale a ordem da planilha e a da posição.
            var pares = grupo
                .SelectMany(
                    (celula, indice) => candidatos.OrderBy(c => c.Posicao).Select(candidato => (
                        Celula: (celula.Linha.Linha, celula.Mes.Mes),
                        candidato.Lancamento,
                        Peso: (mesmaConta(celula.Linha, celula.Mes, candidato.Lancamento) ? PesoDaConta : 0)
                            + (mesmoValor(celula.Mes.Valor, candidato.Lancamento) ? PesoDoValor : 0)
                            + (candidato.Posicao == indice + 1 ? PesoDaPosicao : 0))))
                .OrderByDescending(p => p.Peso);

            var casados = new HashSet<T>(ReferenceEqualityComparer.Instance);
            foreach (var (celula, lancamento, _) in pares)
            {
                if (!_porCelula.ContainsKey(celula) && casados.Add(lancamento))
                {
                    _porCelula.Add(celula, lancamento);
                }
            }
        }
    }

    /// <summary>O lançamento já gravado desta célula, ou <c>null</c> se ela é nova.</summary>
    public T? Buscar(LinhaMensal linha, CelulaDoMes mes) => _porCelula.GetValueOrDefault((linha.Linha, mes.Mes));

    /// <summary>
    /// Chave para gravar uma célula nova, com a menor posição livre. Chamar só para o que vai ser gravado: posições sem
    /// buraco fazem duas importações simultâneas colidirem no índice único.
    /// </summary>
    public string NovaChave(LinhaMensal linha, CelulaDoMes mes)
    {
        var baseDaChave = BaseDe(linha, mes);
        var usadas = PosicoesDe(baseDaChave);
        var posicao = 1;
        while (!usadas.Add(posicao))
        {
            posicao++;
        }

        return ChavesDeOrigem.Montar(baseDaChave, posicao);
    }

    private string BaseDe(LinhaMensal linha, CelulaDoMes mes) =>
        ChavesDeOrigem.Base(_ano, mes.Mes, _aba, linha.Grupo, linha.Descricao);

    private HashSet<int> PosicoesDe(string baseDaChave)
    {
        if (!_posicoesUsadas.TryGetValue(baseDaChave, out var posicoes))
        {
            _posicoesUsadas.Add(baseDaChave, posicoes = []);
        }

        return posicoes;
    }
}
