using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Normalization;

namespace AgendaContatos.Application.Import;

/// <summary>Resultado de importar: o resumo do arquivo e, se houve linha para corrigir, o id do relatorio.</summary>
public sealed record ImportOutcome(ImportResult Result, Guid? ReportId);

public sealed record ImportIssueDto(
    Guid Id,
    int Line,
    string Status,
    string? Field,
    string Message,
    string? Name,
    string? Email,
    string? CountryCode,
    string? PhoneNumber)
{
    public static ImportIssueDto From(ImportIssue issue) => new(
        issue.Id, issue.Line, issue.Status.ToString(), issue.Field, issue.Message,
        issue.RawName, issue.RawEmail, issue.RawCountryCode, issue.RawPhoneNumber);
}

/// <summary>Linha da lista de relatorios: so contagens e metadados, sem os valores pessoais das linhas.</summary>
public sealed record ImportReportSummaryDto(
    Guid Id,
    string? FileName,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    int TotalRows,
    int Imported,
    int OpenIssues)
{
    public static ImportReportSummaryDto From(ImportReport report) => new(
        report.Id, report.FileName, report.CreatedAt, report.ExpiresAt,
        report.TotalRows, report.Imported, report.Issues.Count(i => i.IsOpen));
}

public sealed record ImportReportDto(
    Guid Id,
    string? FileName,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    int TotalRows,
    int Imported,
    int Ignored,
    int Conflicts,
    int Invalid,
    IReadOnlyList<ImportIssueDto> Issues,
    IReadOnlyDictionary<string, string> Hints)
{
    public static ImportReportDto From(ImportReport report) => new(
        report.Id, report.FileName, report.CreatedAt, report.ExpiresAt,
        report.TotalRows, report.Imported, report.Ignored, report.Conflicts, report.Invalid,
        report.Issues.OrderBy(i => i.Line).Select(ImportIssueDto.From).ToList(),
        ImportHints.All);
}

/// <summary>
/// "Padrao esperado" de cada campo, mostrado ao lado do campo na tela de correcao. Texto fixo (nao muda por linha);
/// a mensagem de erro da linha diz O QUE falhou, a dica diz COMO deve ser. As chaves sao os nomes do formulario.
/// </summary>
public static class ImportHints
{
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>
    {
        ["name"] = $"Obrigatório, até {NameNormalizer.MaxLength} caracteres. Espaços repetidos viram um só.",
        ["email"] = "Um único @, sem espaços, letras sem acento, domínio com ponto (ex.: nome@empresa.com). Vira minúsculas.",
        ["countryCode"] = "Código do país (DDI): 1 a 3 dígitos, sem zero à esquerda e sem + (ex.: 55).",
        ["phoneNumber"] = "Só o número, com DDD. Brasil: celular (11 dígitos, começa com 9 após o DDD) ou fixo (10 dígitos). Outros países: 8 a 15 dígitos no total."
    };
}
