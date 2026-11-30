using AgendaContatos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaContatos.Infrastructure.Persistence.Configurations;

internal sealed class ImportReportConfiguration : IEntityTypeConfiguration<ImportReport>
{
    public void Configure(EntityTypeBuilder<ImportReport> builder)
    {
        builder.ToTable("ImportReports");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.FileName).HasMaxLength(ImportReport.MaxStoredLength);

        // Os contadores de conflito/invalida sao calculados a partir das linhas.
        builder.Ignore(r => r.Conflicts);
        builder.Ignore(r => r.Invalid);
        builder.Ignore(r => r.HasOpenIssues);

        // Usado pela exclusao dos relatorios vencidos.
        builder.HasIndex(r => r.ExpiresAt).HasDatabaseName("IX_ImportReports_ExpiresAt");

        builder.HasMany(r => r.Issues)
            .WithOne()
            .HasForeignKey(i => i.ReportId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Issues).HasField("_issues").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
