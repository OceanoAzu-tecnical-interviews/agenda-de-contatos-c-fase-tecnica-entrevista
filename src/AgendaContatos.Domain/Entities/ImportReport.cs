using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Entities;

/// <summary>
/// Relatorio de uma importacao CSV que teve erros. So existe quando ha linha para corrigir; guarda dados
/// pessoais de quem NAO virou contato, por isso tem prazo de vida (<see cref="Retention"/>) e cada linha
/// resolvida perde os dados pessoais. O dominio nao le o relogio: recebe "now".
/// </summary>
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
    {
        ArgumentNullException.ThrowIfNull(issues);

        if (issues.Count == 0)
            throw new InvalidImportOperationException("Só se guarda relatório de importação que tenha linhas com erro.");

        var report = new ImportReport
        {
            Id = Guid.NewGuid(),
            FileName = fileName is { Length: > MaxStoredLength } ? fileName[..MaxStoredLength] : fileName,
            CreatedAt = now,
            ExpiresAt = now + Retention,
            TotalRows = totalRows,
            Imported = imported,
            Ignored = ignored
        };

        report._issues.AddRange(issues.Select(i => ImportIssue.From(i, report.Id)));
        return report;
    }

    /// <summary>Inclusivo no ultimo dia, igual a janela de restauracao dos contatos.</summary>
    public bool IsExpired(DateTimeOffset now) => now > ExpiresAt;

    public ImportIssue? FindIssue(Guid issueId) => _issues.FirstOrDefault(i => i.Id == issueId);

    /// <summary>Marca a linha como corrigida (o contato ja foi criado por quem chama) e conta como importada.</summary>
    public void ResolveIssue(Guid issueId, Guid contactId, DateTimeOffset now)
    {
        if (IsExpired(now))
            throw new InvalidImportOperationException("O relatório expirou.");

        var issue = FindIssue(issueId)
                    ?? throw new InvalidImportOperationException("Linha não encontrada neste relatório.");

        if (!issue.IsOpen)
            throw new InvalidImportOperationException("Esta linha já foi resolvida.");

        issue.Resolve(contactId, now);
        Imported++;
    }
}
