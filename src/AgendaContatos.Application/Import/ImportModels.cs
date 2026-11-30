namespace AgendaContatos.Application.Import;

public enum ImportStatus
{
    /// <summary>Linha valida, gravada.</summary>
    Imported,

    /// <summary>Telefone ja existe com o mesmo nome e e-mail: nada a fazer (reimportar nao gera erro).</summary>
    Ignored,

    /// <summary>Telefone ja existe com dados diferentes, no banco ou numa linha anterior do arquivo.</summary>
    Conflict,

    /// <summary>Linha rejeitada por regra (colunas, nome, e-mail, telefone, DDI).</summary>
    Invalid
}

/// <summary>
/// Uma linha que nao foi importada. <see cref="Line"/> e a linha fisica do arquivo (cabecalho = 1).
/// Os valores brutos (como vieram, sem normalizar) alimentam a tela de correcao; ficam nulos quando a linha
/// nem tem as colunas esperadas.
/// </summary>
public sealed record ImportRowIssue(
    int Line,
    ImportStatus Status,
    string? Field,
    string Message,
    string? Name = null,
    string? Email = null,
    string? CountryCode = null,
    string? PhoneNumber = null);

public sealed record ImportResult(
    int TotalRows,
    int Imported,
    int Ignored,
    int Conflicts,
    int Invalid,
    IReadOnlyList<ImportRowIssue> Issues);
