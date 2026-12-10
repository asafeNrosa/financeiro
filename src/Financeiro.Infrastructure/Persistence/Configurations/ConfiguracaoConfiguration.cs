using Financeiro.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class ConfiguracaoConfiguration : IEntityTypeConfiguration<Configuracao>
{
    public void Configure(EntityTypeBuilder<Configuracao> builder)
    {
        builder.ToTable("Configuracao");
        builder.HasKey(x => x.Id);

        // D-26: linha única de id fixo; uma segunda linha viola a chave primária.
        builder.Property(x => x.Id).ValueGeneratedNever();
    }
}
