namespace Financeiro.Application.Importacoes;

/// <summary>
/// B-09: a linha não pode ser importada. O <see cref="ImportacaoService"/> a captura em cada célula e põe o motivo no
/// relatório; ela nunca sai da importação.
/// </summary>
internal sealed class LinhaIgnoradaException(string motivo) : Exception(motivo);
