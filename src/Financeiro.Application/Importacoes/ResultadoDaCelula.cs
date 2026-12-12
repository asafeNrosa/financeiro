using Financeiro.Domain.Entities;

namespace Financeiro.Application.Importacoes;

/// <summary>D-53: o que aconteceu com uma célula que não foi ignorada.</summary>
/// <param name="Divergencia">Só na célula divergente: o que está gravado e o que está na planilha.</param>
internal sealed record ResultadoDaCelula(bool Gravou, Divergencia? Divergencia = null)
{
    public static readonly ResultadoDaCelula Importada = new(Gravou: true);
    public static readonly ResultadoDaCelula JaImportada = new(Gravou: false);

    public static ResultadoDaCelula Divergente(decimal valorGravado, string contaGravada, string? contaDaPlanilha) =>
        new(Gravou: false, new Divergencia(valorGravado, contaGravada, contaDaPlanilha));
}

internal sealed record Divergencia(decimal ValorGravado, string ContaGravada, string? ContaDaPlanilha);

/// <summary>
/// D-51 e D-53: o que uma célula de ENTRADAS gravou. O depósito só existe quando a conta é um cofrinho; um dos dois pode
/// faltar se foi excluído pelo app.
/// </summary>
internal sealed record EntradaGravada(string Chave, Entrada? Entrada, DepositoCofrinho? Deposito);
