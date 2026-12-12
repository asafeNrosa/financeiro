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

        // D-41: no máximo um pagamento por cartão e mês de referência.
        builder.HasIndex(x => new { x.CartaoId, x.MesReferencia }).IsUnique();

        builder.HasOne<Cartao>().WithMany().HasForeignKey(x => x.CartaoId).OnDelete(DeleteBehavior.Restrict);
    }
}
