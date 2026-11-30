using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Tests;

public class ImportReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private static NewImportIssue Invalid(int line, string field = "email") =>
        new(line, ImportIssueStatus.Invalid, field, "E-mail inválido.", "Maria", "sem-arroba", "55", "11987654321");

    private static NewImportIssue Conflict(int line) =>
        new(line, ImportIssueStatus.Conflict, "phone", "Telefone já cadastrado.", "Joao", "joao@email.com", "55", "21999998888");

    private static ImportReport NewReport(params NewImportIssue[] issues)
        => ImportReport.Create("contatos.csv", totalRows: 10, imported: 6, ignored: 1, issues, Now);

    [Fact]
    public void Create_StoresSummaryIssuesAndRetentionWindow()
    {
        var report = NewReport(Invalid(2), Invalid(5), Conflict(7));

        Assert.NotEqual(Guid.Empty, report.Id);
        Assert.Equal("contatos.csv", report.FileName);
        Assert.Equal(Now, report.CreatedAt);
        Assert.Equal(Now.AddDays(30), report.ExpiresAt);
        Assert.Equal(10, report.TotalRows);
        Assert.Equal(6, report.Imported);
        Assert.Equal(1, report.Ignored);
        Assert.Equal(2, report.Invalid);
        Assert.Equal(1, report.Conflicts);
        Assert.Equal(new[] { 2, 5, 7 }, report.Issues.Select(i => i.Line));
        Assert.True(report.HasOpenIssues);
    }

    [Fact]
    public void Create_KeepsRawValuesAsTypedAndGivesEachIssueItsOwnIdAndReport()
    {
        var report = NewReport(Invalid(2), Invalid(5));

        var first = report.Issues[0];
        Assert.Equal("sem-arroba", first.RawEmail);
        Assert.Equal("Maria", first.RawName);
        Assert.Equal("55", first.RawCountryCode);
        Assert.Equal("11987654321", first.RawPhoneNumber);
        Assert.Equal("email", first.Field);
        Assert.Equal(report.Id, first.ReportId);
        Assert.NotEqual(report.Issues[0].Id, report.Issues[1].Id);
    }

    [Fact]
    public void Create_WithoutIssues_IsRejected_BecauseOnlyReportsWithErrorsArePersisted()
    {
        Assert.Throws<InvalidImportOperationException>(() => NewReport());
    }

    [Theory]
    [InlineData(ImportIssueStatus.Resolved)]
    public void Create_IssueThatIsNotAnErrorToFix_IsRejected(ImportIssueStatus status)
    {
        var issue = new NewImportIssue(2, status, null, "x", "a", "b", "55", "1");

        Assert.Throws<InvalidImportOperationException>(() => NewReport(issue));
    }

    [Fact]
    public void Create_CutsStoredValuesAtTheLimit()
    {
        var huge = new string('x', ImportReport.MaxStoredLength + 300);
        var issue = new NewImportIssue(2, ImportIssueStatus.Invalid, "name", huge, huge, huge, huge, huge);

        var stored = NewReport(issue).Issues[0];

        Assert.Equal(ImportReport.MaxStoredLength, stored.Message.Length);
        Assert.Equal(ImportReport.MaxStoredLength, stored.RawName!.Length);
        Assert.Equal(ImportReport.MaxStoredLength, stored.RawEmail!.Length);
        Assert.Equal(ImportReport.MaxStoredLength, stored.RawCountryCode!.Length);
        Assert.Equal(ImportReport.MaxStoredLength, stored.RawPhoneNumber!.Length);
    }

    [Fact]
    public void IsExpired_IsInclusiveOnThe30thDay_LikeTheRestoreWindow()
    {
        var report = NewReport(Invalid(2));

        Assert.False(report.IsExpired(Now));
        Assert.False(report.IsExpired(Now.AddDays(30)));
        Assert.True(report.IsExpired(Now.AddDays(30).AddSeconds(1)));
    }

    [Fact]
    public void ResolveIssue_MarksIssueResolved_ErasesPersonalData_AndCountsAsImported()
    {
        var report = NewReport(Invalid(2), Conflict(7));
        var issue = report.Issues[0];
        var contactId = Guid.NewGuid();

        report.ResolveIssue(issue.Id, contactId, Now.AddDays(1));

        Assert.Equal(ImportIssueStatus.Resolved, issue.Status);
        Assert.False(issue.IsOpen);
        Assert.Equal(contactId, issue.ContactId);
        Assert.Equal(Now.AddDays(1), issue.ResolvedAt);
        Assert.Null(issue.RawName);
        Assert.Null(issue.RawEmail);
        Assert.Null(issue.RawCountryCode);
        Assert.Null(issue.RawPhoneNumber);
        Assert.Equal(7, report.Imported);
        Assert.Equal(0, report.Invalid);
        Assert.Equal(1, report.Conflicts);
    }

    [Fact]
    public void ResolveIssue_DoesNotTouchOtherIssues()
    {
        var report = NewReport(Invalid(2), Conflict(7));

        report.ResolveIssue(report.Issues[0].Id, Guid.NewGuid(), Now);

        Assert.Equal("joao@email.com", report.Issues[1].RawEmail);
        Assert.True(report.Issues[1].IsOpen);
        Assert.True(report.HasOpenIssues);
    }

    [Fact]
    public void ResolveIssue_LastOpenIssue_ClosesTheReport()
    {
        var report = NewReport(Invalid(2), Conflict(7));

        report.ResolveIssue(report.Issues[0].Id, Guid.NewGuid(), Now);
        report.ResolveIssue(report.Issues[1].Id, Guid.NewGuid(), Now);

        Assert.False(report.HasOpenIssues);
        Assert.Equal(8, report.Imported);
    }

    [Fact]
    public void ResolveIssue_AlreadyResolved_IsRejected_AndDoesNotCountTwice()
    {
        var report = NewReport(Invalid(2));
        var id = report.Issues[0].Id;
        report.ResolveIssue(id, Guid.NewGuid(), Now);

        Assert.Throws<InvalidImportOperationException>(() => report.ResolveIssue(id, Guid.NewGuid(), Now));
        Assert.Equal(7, report.Imported);
    }

    [Fact]
    public void ResolveIssue_UnknownIssue_IsRejected()
    {
        var report = NewReport(Invalid(2));

        Assert.Throws<InvalidImportOperationException>(() => report.ResolveIssue(Guid.NewGuid(), Guid.NewGuid(), Now));
    }

    [Fact]
    public void ResolveIssue_OnExpiredReport_IsRejected()
    {
        var report = NewReport(Invalid(2));

        Assert.Throws<InvalidImportOperationException>(
            () => report.ResolveIssue(report.Issues[0].Id, Guid.NewGuid(), Now.AddDays(31)));
        Assert.True(report.Issues[0].IsOpen);
    }

    [Fact]
    public void FindIssue_ReturnsNullForUnknownId()
    {
        var report = NewReport(Invalid(2));

        Assert.NotNull(report.FindIssue(report.Issues[0].Id));
        Assert.Null(report.FindIssue(Guid.NewGuid()));
    }
}
