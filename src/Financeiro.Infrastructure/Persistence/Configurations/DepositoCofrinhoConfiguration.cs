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

        builder.HasOne<Cofrinho>().WithMany().HasForeignKey(x => x.CofrinhoId).OnDelete(DeleteBehavior.Restrict);
    }
}
