using AgendaContatos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaContatos.Infrastructure.Persistence.Configurations;

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ToTable("Contacts");

        // O Id e gerado pelo dominio (Guid.NewGuid), nao pelo banco.
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(254).IsRequired();
        builder.Property(c => c.DeletedAt);
        builder.Ignore(c => c.IsDeleted);

        // Phone e um value object: vira colunas na mesma tabela (owned type).
        builder.OwnsOne(c => c.Phone, phone =>
        {
            phone.Property(p => p.CountryCode).HasColumnName("PhoneCountryCode").HasMaxLength(3).IsRequired();
            phone.Property(p => p.NationalNumber).HasColumnName("PhoneNationalNumber").HasMaxLength(15).IsRequired();
            phone.Ignore(p => p.Normalized);

            // Garantia final da regra de negocio: nunca dois contatos ATIVOS com o mesmo telefone.
            // Contatos excluidos (DeletedAt preenchido) ficam fora do indice e liberam o numero.
            // Os DDIs nao tem prefixo em comum, entao (DDI, numero) equivale ao numero normalizado.
            phone.HasIndex(p => new { p.CountryCode, p.NationalNumber })
                .IsUnique()
                .HasDatabaseName("UX_Contacts_Phone_Active")
                .HasFilter("[DeletedAt] IS NULL");
        });
        builder.Navigation(c => c.Phone).IsRequired();
    }
}
