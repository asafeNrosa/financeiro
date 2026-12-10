using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Financeiro.Infrastructure.Persistence.Configurations;

internal sealed class CofrinhoConfiguration : IEntityTypeConfiguration<Cofrinho>
{
    /// <summary>D-27: data fixa da carga inicial, como a das categorias (D-25).</summary>
    private static readonly DateTime CargaInicialCriadoEm = new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>RF-03, na ordem da spec; os ids 1 a 8 são fixos (D-27).</summary>
    private static readonly (string Nome, TitularCofrinho Titular)[] CargaInicial =
    [
        ("Cofrinho Ari - Dia a dia", TitularCofrinho.Ari),
        ("Cofrinho Ari - Cartão", TitularCofrinho.Ari),
        ("Cofrinho Ari - Guardado", TitularCofrinho.Ari),
        ("Cofrinho Asafe - Carro", TitularCofrinho.Asafe),
        ("Cofrinho Asafe - Escondido", TitularCofrinho.Asafe),
        ("Compartilhado 1", TitularCofrinho.Compartilhado),
        ("Cofrinho Nubank", TitularCofrinho.Asafe),
        ("Cofrinho Compartilhado 2", TitularCofrinho.Compartilhado),
    ];

    public void Configure(EntityTypeBuilder<Cofrinho> builder)
    {
        builder.ToTable("Cofrinho");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Nome)
            .HasMaxLength(Cofrinho.NomeMaxLength)
            .UseCollation(CategoriaConfiguration.NomeCollation)
            .IsRequired();
        builder.Property(x => x.Objetivo).HasMaxLength(Cofrinho.ObjetivoMaxLength);
        builder.HasIndex(x => x.Nome).IsUnique();

        // D-27: saldo inicial e meta zerados; os valores reais vêm da importação (T-37).
        builder.HasData(CargaInicial.Select((cofrinho, indice) => new
        {
            Id = indice + 1,
            Nome = cofrinho.Nome,
            Titular = cofrinho.Titular,
            Objetivo = (string?)null,
            SaldoInicial = 0m,
            Meta = 0m,
            Ativo = true,
            CriadoEm = CargaInicialCriadoEm,
        }));
    }
}
