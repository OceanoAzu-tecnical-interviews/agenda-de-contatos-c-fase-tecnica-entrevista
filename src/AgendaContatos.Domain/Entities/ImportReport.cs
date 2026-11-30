namespace AgendaContatos.Domain.Entities;

// Esqueleto: a implementacao vem no proximo commit (TDD).
public sealed class ImportReport
{
    /// <summary>Quanto tempo o relatorio (com dados pessoais) fica disponivel.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    /// <summary>Tamanho maximo guardado de cada valor do arquivo; o excedente e cortado.</summary>
    public const int MaxStoredLength = 500;

    private readonly List<ImportIssue> _issues = [];

    public Guid Id { get; private set; }
    public string? FileName { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public int TotalRows { get; private set; }
    public int Imported { get; private set; }
    public int Ignored { get; private set; }

    public IReadOnlyList<ImportIssue> Issues => _issues;

    public int Conflicts => _issues.Count(i => i.Status == ImportIssueStatus.Conflict);
    public int Invalid => _issues.Count(i => i.Status == ImportIssueStatus.Invalid);
    public bool HasOpenIssues => _issues.Any(i => i.IsOpen);

    private ImportReport()
    {
    }

    public static ImportReport Create(
        string? fileName, int totalRows, int imported, int ignored,
        IReadOnlyCollection<NewImportIssue> issues, DateTimeOffset now)
        => throw new NotImplementedException();

    public bool IsExpired(DateTimeOffset now) => throw new NotImplementedException();

    public ImportIssue? FindIssue(Guid issueId) => _issues.FirstOrDefault(i => i.Id == issueId);

    public void ResolveIssue(Guid issueId, Guid contactId, DateTimeOffset now) => throw new NotImplementedException();
}
