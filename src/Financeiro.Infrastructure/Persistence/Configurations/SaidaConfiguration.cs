using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class SaidaConfiguration : IEntityTypeConfiguration<Saida>
{
    public void Configure(EntityTypeBuilder<Saida> builder)
    {
        MovimentoConstraints.ValorPositivo(builder, "Saida");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Descricao).HasMaxLength(MovimentoConstraints.DescricaoMaxLength).IsRequired();
        builder.Property(x => x.OrigemImportacao).HasMaxLength(MovimentoConstraints.OrigemImportacaoMaxLength);

        builder.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cartao>().WithMany().HasForeignKey(x => x.CartaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Cofrinho>().WithMany().HasForeignKey(x => x.CofrinhoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SerieSaida>().WithMany().HasForeignKey(x => x.SerieId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Data);
        builder.HasIndex(x => x.SerieId);

        // D-48 e B-14: uma ocorrência da série por data, para duas viradas simultâneas não duplicarem.
        // As avulsas têm SerieId nulo e não são afetadas.
        builder.HasIndex(x => new { x.SerieId, x.Data }).IsUnique();

        // Seção 4 do plano: único onde não nulo. No MariaDB, índice único já aceita vários NULL.
        builder.HasIndex(x => x.OrigemImportacao).IsUnique();
    }
}
