using AgendaContatos.Application.Import;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Repositories;

internal sealed class ImportReportRepository(AppDbContext db) : IImportReportRepository
{
    public async Task AddAsync(ImportReport report, CancellationToken ct = default)
        => await db.ImportReports.AddAsync(report, ct);

    public Task<ImportReport?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.ImportReports.Include(r => r.Issues).FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<ImportReport>> ListAsync(CancellationToken ct = default)
        => await db.ImportReports.AsNoTracking().Include(r => r.Issues).ToListAsync(ct);

    public void Remove(ImportReport report) => db.ImportReports.Remove(report);

    public Task<int> DeleteByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
        => db.ImportReports.Where(r => ids.Contains(r.Id)).ExecuteDeleteAsync(ct);

    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct = default)
        // Um unico DELETE no banco; as linhas saem pela cascata da chave estrangeira.
        => db.ImportReports.Where(r => r.ExpiresAt < now).ExecuteDeleteAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
