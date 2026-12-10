using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence;

/// <summary>Restrições e tamanhos de coluna comuns aos mapeamentos (seção 4 do plano).</summary>
internal static class MovimentoConstraints
{
    public const int NomeMaxLength = 100;
    public const int DescricaoMaxLength = 200;
    public const int OrigemImportacaoMaxLength = 255;

    /// <summary>Seção 4 do plano: <c>Valor &gt; 0</c> por restrição de banco em todos os movimentos.</summary>
    public static void ValorPositivo<T>(EntityTypeBuilder<T> builder, string tabela)
        where T : class =>
        builder.ToTable(tabela, t => t.HasCheckConstraint($"CK_{tabela}_Valor_Positivo", "`Valor` > 0"));
}
