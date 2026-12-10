using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class EntradaConfiguration : IEntityTypeConfiguration<Entrada>
{
    public void Configure(EntityTypeBuilder<Entrada> builder)
    {
        MovimentoConstraints.ValorPositivo(builder, "Entrada");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Descricao).HasMaxLength(MovimentoConstraints.DescricaoMaxLength);
        builder.Property(x => x.OrigemImportacao).HasMaxLength(MovimentoConstraints.OrigemImportacaoMaxLength);

        builder.HasIndex(x => x.Data);

        // Seção 4 do plano: único onde não nulo. No MariaDB, índice único já aceita vários NULL.
        builder.HasIndex(x => x.OrigemImportacao).IsUnique();
    }
}
