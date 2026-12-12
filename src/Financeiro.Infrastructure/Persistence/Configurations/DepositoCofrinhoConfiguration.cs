using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class DepositoCofrinhoConfiguration : IEntityTypeConfiguration<DepositoCofrinho>
{
    public void Configure(EntityTypeBuilder<DepositoCofrinho> builder)
    {
        MovimentoConstraints.ValorPositivo(builder, "DepositoCofrinho");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrigemImportacao).HasMaxLength(MovimentoConstraints.OrigemImportacaoMaxLength);

        builder.HasOne<Cofrinho>().WithMany().HasForeignKey(x => x.CofrinhoId).OnDelete(DeleteBehavior.Restrict);

        // Seção 4 do plano e D-51: único onde não nulo. No MariaDB, índice único já aceita vários NULL.
        builder.HasIndex(x => x.OrigemImportacao).IsUnique();
    }
}
