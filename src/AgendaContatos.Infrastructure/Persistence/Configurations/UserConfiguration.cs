using AgendaContatos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaContatos.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Login).IsRequired().HasMaxLength(User.LoginMaxLength);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(200);

        // O login e normalizado (minusculo), entao a unicidade do banco ja basta, sem depender de collation.
        builder.HasIndex(u => u.Login).IsUnique().HasDatabaseName("UX_Users_Login");
    }
}
