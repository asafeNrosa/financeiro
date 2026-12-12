namespace Financeiro.Application.Importacoes;

/// <summary>O que uma célula de valor da planilha traz (D-51).</summary>
public enum TipoDeCelula
{
    Vazia = 1,
    Numero = 2,

    /// <summary>Texto, data, erro ou qualquer outro conteúdo que não é número (B-09).</summary>
    NaoNumerica = 3,
    Formula = 4,
}

/// <summary>Célula de valor, já em <c>decimal</c> (C-10).</summary>
/// <param name="Endereco">Endereço na aba, por exemplo <c>D15</c>.</param>
/// <param name="Numero">Zero quando o tipo não é <see cref="TipoDeCelula.Numero"/>.</param>
/// <param name="Texto">O conteúdo como texto, para o relatório.</param>
public sealed record CelulaDeValor(string Endereco, TipoDeCelula Tipo, decimal Numero, string? Texto)
{
    /// <summary>D-50: célula vazia ou com zero é ignorada sem registro.</summary>
    public bool SemValor => Tipo == TipoDeCelula.Vazia || (Tipo == TipoDeCelula.Numero && Numero == 0m);
}

/// <summary>Um par de colunas do mês: o valor e a "Forma PGTO / Conta" (ou o cofrinho, na movimentação).</summary>
public sealed record CelulaDoMes(int Mes, CelulaDeValor Valor, string? Forma);

/// <summary>Uma linha com pares mês a mês.</summary>
/// <param name="Grupo">Coluna B: pessoa, categoria ou "MOV. COFRINHO".</param>
/// <param name="Descricao">Coluna C.</param>
public sealed record LinhaMensal(int Linha, string? Grupo, string? Descricao, IReadOnlyList<CelulaDoMes> Meses);

/// <summary>Uma linha da aba COFRINHOS.</summary>
public sealed record LinhaDeCofrinho(
    int Linha, string? Nome, string? Titular, string? Objetivo, CelulaDeValor SaldoInicial, CelulaDeValor Meta);

/// <summary>
/// RF-21 e D-50: as células da planilha que a importação usa, sem interpretação. Textos sem espaços nas pontas;
/// vazio vira nulo. Quem lê o arquivo é o <see cref="IPlanilhaReader"/>; as regras ficam no <see cref="ImportacaoService"/>.
/// </summary>
public sealed record PlanilhaLida(
    CelulaDeValor SaldoInicialAri,
    CelulaDeValor SaldoInicialAsafe,
    IReadOnlyList<LinhaDeCofrinho> Cofrinhos,
    IReadOnlyList<LinhaMensal> Entradas,
    IReadOnlyList<LinhaMensal> Saidas,
    IReadOnlyList<LinhaMensal> MovimentosDeCofrinho);
