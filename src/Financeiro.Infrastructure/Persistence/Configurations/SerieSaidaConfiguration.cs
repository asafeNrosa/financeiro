using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class SerieSaidaConfiguration : IEntityTypeConfiguration<SerieSaida>
{
    public void Configure(EntityTypeBuilder<SerieSaida> builder)
    {
        MovimentoConstraints.ValorPositivo(builder, "SerieSaida");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Descricao).HasMaxLength(MovimentoConstraints.DescricaoMaxLength).IsRequired();

        builder.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cartao>().WithMany().HasForeignKey(x => x.CartaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cofrinho>().WithMany().HasForeignKey(x => x.CofrinhoId).OnDelete(DeleteBehavior.Restrict);
    }
}
