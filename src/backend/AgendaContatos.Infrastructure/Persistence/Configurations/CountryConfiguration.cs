using AgendaContatos.Infrastructure.Persistence.Entities;
using AgendaContatos.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaContatos.Infrastructure.Persistence.Configurations;

internal sealed class CountryConfiguration : IEntityTypeConfiguration<Country>
{
    public void Configure(EntityTypeBuilder<Country> builder)
    {
        builder.ToTable("Countries");

        // A chave e o ISO do pais; o DDI pode se repetir (EUA e Canada usam "1").
        builder.HasKey(c => c.Iso2);
        builder.Property(c => c.Iso2).HasMaxLength(2).IsFixedLength();
        builder.Property(c => c.Name).HasMaxLength(100).IsRequired();
        builder.Property(c => c.CountryCode).HasMaxLength(3).IsRequired();
        builder.HasIndex(c => c.CountryCode);

        builder.HasData(CountrySeed.All);
    }
}
