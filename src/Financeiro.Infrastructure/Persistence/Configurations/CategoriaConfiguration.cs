using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class CategoriaConfiguration : IEntityTypeConfiguration<Categoria>
{
    /// <summary>D-25: sem diferenciar maiúsculas nem acentos, para o índice único do nome.</summary>
    public const string NomeCollation = "utf8mb4_uca1400_ai_ci";

    /// <summary>D-25: data fixa da carga inicial, para a migration não mudar a cada geração.</summary>
    private static readonly DateTime CargaInicialCriadoEm = new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>RF-01, na ordem da spec; os ids 1 a 13 são fixos (D-25).</summary>
    private static readonly string[] CargaInicial =
    [
        "Casa", "Veículos", "Financiamento", "Renegociações", "Previdência & Seguros", "Assinaturas", "Igreja",
        "Missões", "Lazer", "Presentes", "Extras", "Saúde", "Alimentação",
    ];

    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ToTable("Categoria");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Nome)
            .HasMaxLength(Categoria.NomeMaxLength)
            .UseCollation(NomeCollation)
            .IsRequired();
        builder.HasIndex(x => x.Nome).IsUnique();

        builder.HasData(CargaInicial.Select((nome, indice) => new
        {
            Id = indice + 1,
            Nome = nome,
            Ativa = true,
            CriadoEm = CargaInicialCriadoEm,
        }));
    }
}
