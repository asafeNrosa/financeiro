using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class FaturaPagamentoConfiguration : IEntityTypeConfiguration<FaturaPagamento>
{
    public void Configure(EntityTypeBuilder<FaturaPagamento> builder)
    {
        builder.ToTable("FaturaPagamento");
        builder.HasKey(x => x.Id);

        builder.HasOne<Cartao>().WithMany().HasForeignKey(x => x.CartaoId).OnDelete(DeleteBehavior.Restrict);
    }
}
