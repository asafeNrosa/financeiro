using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class CofrinhoConfiguration : IEntityTypeConfiguration<Cofrinho>
{
    public void Configure(EntityTypeBuilder<Cofrinho> builder)
    {
        builder.ToTable("Cofrinho");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Nome).HasMaxLength(MovimentoConstraints.NomeMaxLength).IsRequired();
        builder.Property(x => x.Objetivo).HasMaxLength(MovimentoConstraints.DescricaoMaxLength);
    }
}
