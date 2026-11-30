namespace AgendaContatos.Domain.Entities;

public enum ImportIssueStatus
{
    /// <summary>Linha rejeitada por regra (formato, colunas, DDI...). Pode ser corrigida.</summary>
    Invalid,

    /// <summary>Telefone ja cadastrado com outros dados. Pode ser corrigida.</summary>
    Conflict,

    /// <summary>Corrigida: virou contato e os dados pessoais foram apagados do relatorio.</summary>
    Resolved
}

/// <summary>Dados de uma linha problematica, como saem da importacao (ainda sem Id).</summary>
public sealed record NewImportIssue(
    int Line,
    ImportIssueStatus Status,
    string? Field,
    string Message,
    string? Name,
    string? Email,
    string? CountryCode,
    string? PhoneNumber);

/// <summary>
/// Uma linha do CSV que nao foi importada. Guarda os valores COMO VIERAM do arquivo para a tela de
/// correcao; sao dados pessoais, entao sao apagados assim que a linha e resolvida.
/// </summary>
public sealed class ImportIssue
{
    public Guid Id { get; private set; }
    public Guid ReportId { get; private set; }
    public int Line { get; private set; }
    public ImportIssueStatus Status { get; private set; }
    public string? Field { get; private set; }
    public string Message { get; private set; } = string.Empty;

    public string? RawName { get; private set; }
    public string? RawEmail { get; private set; }
    public string? RawCountryCode { get; private set; }
    public string? RawPhoneNumber { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }
    public Guid? ContactId { get; private set; }

    public bool IsOpen => Status != ImportIssueStatus.Resolved;

    private ImportIssue()
    {
    }

    internal static ImportIssue From(NewImportIssue source, Guid reportId) => throw new NotImplementedException();

    internal void Resolve(Guid contactId, DateTimeOffset now) => throw new NotImplementedException();
}
