using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Import;

/// <summary>
/// Relatorio de importacao: importa o arquivo e, se sobrar linha com erro, guarda um relatorio para a tela
/// de correcao (consultar, corrigir linha a linha, descartar). Linhas "ignoradas" (contato identico ja existe)
/// nao entram: nao ha o que corrigir.
/// </summary>
public sealed class ImportReportService(
    ContactImportService importer,
    ContactService contactService,
    IContactRepository contacts,
    IImportReportRepository reports,
    TimeProvider clock)
{
    public async Task<ImportOutcome> ImportAsync(string csvText, string? fileName, CancellationToken ct = default)
    {
        var result = await importer.ImportAsync(csvText, ct);

        var problems = result.Issues
            .Where(i => i.Status is ImportStatus.Invalid or ImportStatus.Conflict)
            .Select(i => new NewImportIssue(
                i.Line,
                i.Status == ImportStatus.Conflict ? ImportIssueStatus.Conflict : ImportIssueStatus.Invalid,
                i.Field, i.Message, i.Name, i.Email, i.CountryCode, i.PhoneNumber))
            .ToList();

        if (problems.Count == 0)
            return new ImportOutcome(result, null);

        var report = ImportReport.Create(fileName, result.TotalRows, result.Imported, result.Ignored, problems, clock.GetUtcNow());

        await reports.AddAsync(report, ct);
        await reports.SaveChangesAsync(ct);

        return new ImportOutcome(result, report.Id);
    }

    /// <summary>Relatorios ainda validos, do mais novo para o mais antigo (os vencidos esperam o expurgo e ja contam como inexistentes).</summary>
    public async Task<IReadOnlyList<ImportReportSummaryDto>> ListAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var all = await reports.ListAsync(ct);

        return all.Where(r => !r.IsExpired(now))
            .OrderByDescending(r => r.CreatedAt)
            .Select(ImportReportSummaryDto.From)
            .ToList();
    }

    public async Task<ImportReportDto> GetAsync(Guid reportId, CancellationToken ct = default)
        => ImportReportDto.From(await GetActiveAsync(reportId, ct));

    /// <summary>
    /// Corrige a linha inteira: valida pelas MESMAS regras do cadastro, cria o contato e marca a linha como resolvida
    /// num unico save (ou tudo, ou nada). Se algo falhar, o erro volta igual ao do cadastro e a linha continua aberta.
    /// </summary>
    public async Task<ContactDto> CorrectAsync(
        Guid reportId, Guid issueId, CreateContactRequest correction, CancellationToken ct = default)
    {
        var report = await GetActiveAsync(reportId, ct);
        var issue = report.FindIssue(issueId) ?? throw ImportReportNotFoundException.Issue(issueId);

        var contact = await contactService.BuildNewContactAsync(correction, ct);

        report.ResolveIssue(issue.Id, contact.Id, clock.GetUtcNow());

        // O repositorio de relatorios e o de contatos compartilham o DbContext: este save grava os dois.
        await contacts.AddAsync(contact, ct);
        await reports.SaveChangesAsync(ct);

        return ContactDto.From(contact);
    }

    public async Task DiscardAsync(Guid reportId, CancellationToken ct = default)
    {
        var report = await GetActiveAsync(reportId, ct);

        reports.Remove(report);
        await reports.SaveChangesAsync(ct);
    }

    private async Task<ImportReport> GetActiveAsync(Guid reportId, CancellationToken ct)
    {
        var report = await reports.GetByIdAsync(reportId, ct);

        // Expirado = como se nao existisse: o prazo existe por causa dos dados pessoais guardados.
        if (report is null || report.IsExpired(clock.GetUtcNow()))
            throw ImportReportNotFoundException.Report(reportId);

        return report;
    }
}
