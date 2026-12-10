using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class TransferenciaConfiguration : IEntityTypeConfiguration<Transferencia>
{
    public void Configure(EntityTypeBuilder<Transferencia> builder)
    {
        MovimentoConstraints.ValorPositivo(builder, "Transferencia");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Descricao).HasMaxLength(MovimentoConstraints.DescricaoMaxLength).IsRequired();

        // Origem e Destino são derivados do Sentido; não viram coluna.
        builder.Ignore(x => x.Origem);
        builder.Ignore(x => x.Destino);
    }
}
