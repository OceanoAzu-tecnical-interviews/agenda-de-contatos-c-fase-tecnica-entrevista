using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Normalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaContatos.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public const string EmailIndexName = "UX_Users_Email";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Login).IsRequired().HasMaxLength(User.LoginMaxLength);
        builder.Property(u => u.Name).IsRequired().HasMaxLength(NameNormalizer.MaxLength);
        builder.Property(u => u.Email).IsRequired().HasMaxLength(254);
        builder.Property(u => u.Role).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(200);

        // O login e normalizado (minusculo), entao a unicidade do banco ja basta, sem depender de collation.
        builder.HasIndex(u => u.Login).IsUnique().HasDatabaseName("UX_Users_Login");

        // Idem para o e-mail (normalizado em minusculas): duas contas nao podem usar o mesmo.
        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName(EmailIndexName);
    }
}
