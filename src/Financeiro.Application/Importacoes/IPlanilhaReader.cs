using Financeiro.Application.Errors;

namespace Financeiro.Application.Importacoes;

/// <summary>
/// Lê o <c>.xlsx</c> no layout do D-50. A implementação fica na Infraestrutura (D-49): esta interface não conhece
/// a biblioteca de planilhas.
/// </summary>
public interface IPlanilhaReader
{
    /// <param name="arquivo">Conteúdo do arquivo; precisa aceitar reposicionamento.</param>
    /// <exception cref="ValidationException">O arquivo não é um <c>.xlsx</c> ou falta alguma das abas esperadas.</exception>
    PlanilhaLida Ler(Stream arquivo);
}
