using AgendaContatos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaContatos.Infrastructure.Persistence.Configurations;

internal sealed class ImportIssueConfiguration : IEntityTypeConfiguration<ImportIssue>
{
    public void Configure(EntityTypeBuilder<ImportIssue> builder)
    {
        builder.ToTable("ImportIssues");

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();

        // Texto legivel no banco (Invalid, Conflict, Resolved) em vez de um numero.
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(i => i.Field).HasMaxLength(20);

        var max = ImportReport.MaxStoredLength;
        builder.Property(i => i.Message).HasMaxLength(max).IsRequired();
        builder.Property(i => i.RawName).HasMaxLength(max);
        builder.Property(i => i.RawEmail).HasMaxLength(max);
        builder.Property(i => i.RawCountryCode).HasMaxLength(max);
        builder.Property(i => i.RawPhoneNumber).HasMaxLength(max);

        // ContactId e so uma referencia, SEM chave estrangeira: o contato pode ser expurgado depois
        // e isso nao pode ser bloqueado por um relatorio.
        builder.Property(i => i.ContactId);

        builder.Ignore(i => i.IsOpen);
        builder.HasIndex(i => new { i.ReportId, i.Line }).HasDatabaseName("IX_ImportIssues_Report_Line");
    }
}
