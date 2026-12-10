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
        builder.Property(x => x.Nome)
            .HasMaxLength(Cartao.NomeMaxLength)
            .UseCollation(CategoriaConfiguration.NomeCollation)
            .IsRequired();

        // D-28: o nome não se repete para a mesma pessoa (sem diferenciar maiúsculas nem acentos).
        builder.HasIndex(x => new { x.Pessoa, x.Nome }).IsUnique();
    }
}
