using AgendaContatos.Application.Import;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Tests.Fakes;

/// <summary>
/// Em memoria, imitando o EF: relatorio e contatos compartilham o mesmo DbContext, entao UM SaveChangesAsync
/// grava os dois. Por isso este fake repassa o save ao <see cref="FakeContactRepository"/>.
/// </summary>
public sealed class FakeImportReportRepository(FakeContactRepository contacts) : IImportReportRepository
{
    private readonly List<ImportReport> _pending = [];
    private readonly List<ImportReport> _removed = [];

    public List<ImportReport> Items { get; } = [];

    public int SaveCalls { get; private set; }

    public Task AddAsync(ImportReport report, CancellationToken ct = default)
    {
        _pending.Add(report);
        return Task.CompletedTask;
    }

    public Task<ImportReport?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(r => r.Id == id));

    public Task<IReadOnlyList<ImportReport>> ListAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ImportReport>>(Items.ToList());

    public void Remove(ImportReport report) => _removed.Add(report);

    public Task<int> DeleteByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
        => Task.FromResult(Items.RemoveAll(r => ids.Contains(r.Id)));

    public Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct = default)
        => Task.FromResult(Items.RemoveAll(r => r.IsExpired(now)));

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCalls++;

        // Mesma transacao: se o contato falhar, nada do relatorio e gravado.
        await contacts.SaveChangesAsync(ct);

        Items.AddRange(_pending);
        _pending.Clear();
        foreach (var report in _removed)
            Items.Remove(report);
        _removed.Clear();
    }
}
