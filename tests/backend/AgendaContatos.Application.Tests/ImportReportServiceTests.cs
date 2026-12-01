using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Import;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Tests;

public class ImportReportServiceTests
{
    private const string Header = "nome,email,ddi,telefone";

    private readonly FakeContactRepository _contacts = new();
    private readonly FakeImportReportRepository _reports;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly ImportReportService _service;

    public ImportReportServiceTests()
    {
        var countries = new FakeCountryRepository("55", "351");
        _reports = new FakeImportReportRepository(_contacts);
        _service = new ImportReportService(
            new ContactImportService(_contacts, countries),
            new ContactService(_contacts, countries, _clock),
            _contacts,
            _reports,
            _clock);
    }

    private static string Csv(params string[] rows) => string.Join("\n", new[] { Header }.Concat(rows));

    /// <summary>Importa um arquivo com uma linha invalida (2) e um conflito (3) e devolve o relatorio.</summary>
    private async Task<ImportReportDto> ImportWithTwoProblemsAsync()
    {
        _contacts.Items.Add(Contact.Create("Ana", "ana@email.com", Phone.Create("55", "11911112222")));

        var outcome = await _service.ImportAsync(
            Csv("Joao,joao-sem-arroba,55,11987654321",       // linha 2: e-mail invalido
                "Outra Ana,outra@email.com,55,11911112222"), // linha 3: telefone da Ana
            "contatos.csv");

        return await _service.GetAsync(outcome.ReportId!.Value);
    }

    // ---------- Import ----------

    [Fact]
    public async Task Import_WithoutProblems_DoesNotCreateReport()
    {
        var outcome = await _service.ImportAsync(Csv("Maria,maria@email.com,55,11987654321"), "ok.csv");

        Assert.Equal(1, outcome.Result.Imported);
        Assert.Null(outcome.ReportId);
        Assert.Empty(_reports.Items);
    }

    [Fact]
    public async Task Import_OnlyIgnoredRows_DoesNotCreateReport()
    {
        _contacts.Items.Add(Contact.Create("Ana", "ana@email.com", Phone.Create("55", "11911112222")));

        var outcome = await _service.ImportAsync(Csv("Ana,ana@email.com,55,11911112222"), "repetido.csv");

        Assert.Equal(1, outcome.Result.Ignored);
        Assert.Null(outcome.ReportId);
        Assert.Empty(_reports.Items);
    }

    [Fact]
    public async Task Import_WithInvalidAndConflict_SavesReportWithRawValuesAsTheyCame()
    {
        var report = await ImportWithTwoProblemsAsync();

        Assert.Equal("contatos.csv", report.FileName);
        Assert.Equal(2, report.TotalRows);
        Assert.Equal(0, report.Imported);
        Assert.Equal(1, report.Invalid);
        Assert.Equal(1, report.Conflicts);
        Assert.Equal(_clock.GetUtcNow().AddDays(30), report.ExpiresAt);

        var invalid = report.Issues.Single(i => i.Line == 2);
        Assert.Equal("Invalid", invalid.Status);
        Assert.Equal("email", invalid.Field);
        Assert.Equal("joao-sem-arroba", invalid.Email); // valor original, sem normalizar
        Assert.Equal("Joao", invalid.Name);
        Assert.Equal("55", invalid.CountryCode);
        Assert.Equal("11987654321", invalid.PhoneNumber);

        var conflict = report.Issues.Single(i => i.Line == 3);
        Assert.Equal("Conflict", conflict.Status);
        Assert.Equal("phone", conflict.Field);
        Assert.Equal("outra@email.com", conflict.Email);
    }

    [Fact]
    public async Task Import_RowWithWrongColumnCount_IsReportedWithoutRawValues()
    {
        var outcome = await _service.ImportAsync(Csv("Maria,maria@email.com,55"), "curto.csv");

        var report = await _service.GetAsync(outcome.ReportId!.Value);
        var issue = Assert.Single(report.Issues);
        Assert.Equal("Invalid", issue.Status);
        Assert.Null(issue.Email);
    }

    [Fact]
    public async Task Import_InvalidFile_PropagatesCsvFormatExceptionAndSavesNothing()
    {
        await Assert.ThrowsAsync<CsvFormatException>(() => _service.ImportAsync("nome,email\nA,a@a.com", "ruim.csv"));

        Assert.Empty(_reports.Items);
    }

    // ---------- Get ----------

    [Fact]
    public async Task Get_ReturnsFixedHintsPerField()
    {
        var report = await ImportWithTwoProblemsAsync();

        Assert.Contains("name", report.Hints.Keys);
        Assert.Contains("email", report.Hints.Keys);
        Assert.Contains("countryCode", report.Hints.Keys);
        Assert.Contains("phoneNumber", report.Hints.Keys);
        Assert.All(report.Hints.Values, h => Assert.False(string.IsNullOrWhiteSpace(h)));
    }

    [Fact]
    public async Task Get_UnknownReport_ThrowsNotFound()
        => await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.GetAsync(Guid.NewGuid()));

    [Fact]
    public async Task Get_ExpiredReport_ThrowsNotFound_ButLastDayStillWorks()
    {
        var report = await ImportWithTwoProblemsAsync();

        _clock.Advance(ImportReport.Retention); // exatamente 30 dias: ainda vale
        await _service.GetAsync(report.Id);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.GetAsync(report.Id));
    }

    // ---------- Correct ----------

    [Fact]
    public async Task Correct_ValidRow_CreatesContactAndResolvesIssueInOneSave()
    {
        var report = await ImportWithTwoProblemsAsync();
        var issueId = report.Issues.Single(i => i.Line == 2).Id;
        var savesBefore = _contacts.SaveCalls;

        var contact = await _service.CorrectAsync(
            report.Id, issueId, new CreateContactRequest("  Joao   Souza ", "JOAO@email.com", "55", "(11) 98765-4321"));

        Assert.Equal("Joao Souza", contact.Name);
        Assert.Equal("5511987654321", contact.PhoneNormalized);
        Assert.Equal(savesBefore + 1, _contacts.SaveCalls); // um unico save grava contato + linha resolvida
        Assert.Contains(_contacts.Items, c => c.Id == contact.Id);

        var updated = await _service.GetAsync(report.Id);
        Assert.Equal(1, updated.Imported);
        var resolved = updated.Issues.Single(i => i.Id == issueId);
        Assert.Equal("Resolved", resolved.Status);
        Assert.Null(resolved.Email); // dado pessoal apagado do relatorio
        Assert.Null(resolved.PhoneNumber);
    }

    [Fact]
    public async Task Correct_InvalidData_Throws_AndIssueStaysOpenWithoutCreatingContact()
    {
        var report = await ImportWithTwoProblemsAsync();
        var issueId = report.Issues.Single(i => i.Line == 2).Id;
        var contactsBefore = _contacts.Items.Count;

        var ex = await Assert.ThrowsAsync<InvalidContactException>(() => _service.CorrectAsync(
            report.Id, issueId, new CreateContactRequest("Joao", "ainda-errado", "55", "11987654321")));

        Assert.Equal("email", ex.Field);
        Assert.Equal(contactsBefore, _contacts.Items.Count);
        var again = await _service.GetAsync(report.Id);
        Assert.Equal("Invalid", again.Issues.Single(i => i.Id == issueId).Status);
        Assert.Equal(0, again.Imported);
    }

    [Fact]
    public async Task Correct_PhoneTakenByAnotherContact_ThrowsConflict_AndIssueStaysOpen()
    {
        var report = await ImportWithTwoProblemsAsync();
        var conflictId = report.Issues.Single(i => i.Line == 3).Id;

        await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(() => _service.CorrectAsync(
            report.Id, conflictId, new CreateContactRequest("Outra Ana", "outra@email.com", "55", "11911112222")));

        var again = await _service.GetAsync(report.Id);
        Assert.Equal("Conflict", again.Issues.Single(i => i.Id == conflictId).Status);
    }

    [Fact]
    public async Task Correct_InvalidDdi_Throws()
    {
        var report = await ImportWithTwoProblemsAsync();
        var issueId = report.Issues.Single(i => i.Line == 2).Id;

        await Assert.ThrowsAsync<InvalidPhoneException>(() => _service.CorrectAsync(
            report.Id, issueId, new CreateContactRequest("Joao", "joao@email.com", "999", "11987654321")));
    }

    [Fact]
    public async Task Correct_SameIssueTwice_ThrowsAndDoesNotCreateSecondContact()
    {
        var report = await ImportWithTwoProblemsAsync();
        var issueId = report.Issues.Single(i => i.Line == 2).Id;
        await _service.CorrectAsync(report.Id, issueId, new CreateContactRequest("Joao", "joao@email.com", "55", "11987654321"));
        var contactsAfterFirst = _contacts.Items.Count;

        await Assert.ThrowsAsync<InvalidImportOperationException>(() => _service.CorrectAsync(
            report.Id, issueId, new CreateContactRequest("Joao", "joao@email.com", "55", "11999990000")));

        Assert.Equal(contactsAfterFirst, _contacts.Items.Count);
    }

    [Fact]
    public async Task Correct_UnknownIssueOrReport_ThrowsNotFound()
    {
        var report = await ImportWithTwoProblemsAsync();
        var request = new CreateContactRequest("Joao", "joao@email.com", "55", "11987654321");

        await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.CorrectAsync(report.Id, Guid.NewGuid(), request));
        await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.CorrectAsync(Guid.NewGuid(), Guid.NewGuid(), request));
    }

    [Fact]
    public async Task Correct_ExpiredReport_ThrowsNotFound()
    {
        var report = await ImportWithTwoProblemsAsync();
        var issueId = report.Issues.Single(i => i.Line == 2).Id;
        _clock.Advance(ImportReport.Retention + TimeSpan.FromSeconds(1));

        await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.CorrectAsync(
            report.Id, issueId, new CreateContactRequest("Joao", "joao@email.com", "55", "11987654321")));
    }

    // ---------- Discard ----------

    [Fact]
    public async Task Discard_RemovesTheReport()
    {
        var report = await ImportWithTwoProblemsAsync();

        await _service.DiscardAsync(report.Id);

        Assert.Empty(_reports.Items);
        await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.GetAsync(report.Id));
    }

    [Fact]
    public async Task Discard_UnknownReport_ThrowsNotFound()
        => await Assert.ThrowsAsync<ImportReportNotFoundException>(() => _service.DiscardAsync(Guid.NewGuid()));

    // ---------- Listagem ----------

    [Fact]
    public async Task List_ReturnsSummariesWithOpenIssueCount_NewestFirst_WithoutPersonalData()
    {
        var first = await ImportWithTwoProblemsAsync();
        _clock.Advance(TimeSpan.FromHours(1));
        var second = (await _service.ImportAsync(Csv("Joao,sem-arroba,55,11987654321"), "outro.csv")).ReportId!.Value;

        var list = await _service.ListAsync();

        Assert.Equal(new[] { second, first.Id }, list.Select(r => r.Id));
        Assert.Equal(2, list[1].OpenIssues);
        Assert.Equal(1, list[0].OpenIssues);
        Assert.Equal("outro.csv", list[0].FileName);
    }

    [Fact]
    public async Task List_OpenIssuesDropWhenALineIsCorrected()
    {
        var report = await ImportWithTwoProblemsAsync();
        var invalidLine = report.Issues.Single(i => i.Status == "Invalid");
        await _service.CorrectAsync(report.Id, invalidLine.Id, new("Joao", "joao@email.com", "55", "11987654321"));

        var summary = Assert.Single(await _service.ListAsync());

        Assert.Equal(1, summary.OpenIssues);
    }

    [Fact]
    public async Task List_HidesExpiredReports()
    {
        await ImportWithTwoProblemsAsync();
        _clock.Advance(TimeSpan.FromDays(30) + TimeSpan.FromSeconds(1));

        Assert.Empty(await _service.ListAsync());
    }
}
