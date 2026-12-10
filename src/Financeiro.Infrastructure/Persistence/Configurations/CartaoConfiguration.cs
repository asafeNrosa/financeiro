using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class CartaoConfiguration : IEntityTypeConfiguration<Cartao>
{
    public void Configure(EntityTypeBuilder<Cartao> builder)
    {
        builder.ToTable("Cartao");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Nome).HasMaxLength(MovimentoConstraints.NomeMaxLength).IsRequired();
    }
}
