using AgendaContatos.Application.Purge;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Tests;

public class PurgeServiceTests
{
    private readonly FakeContactRepository _contacts = new();
    private readonly FakeImportReportRepository _reports;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PurgeService _service;

    public PurgeServiceTests()
    {
        _reports = new FakeImportReportRepository(_contacts);
        _service = new PurgeService(_contacts, _reports, _clock);
    }

    private Contact DeletedDaysAgo(string phone, double days)
    {
        var contact = Contact.Create("Maria", "maria@email.com", Phone.Create("55", phone));
        contact.Delete(_clock.GetUtcNow() - TimeSpan.FromDays(days));
        _contacts.Items.Add(contact);
        return contact;
    }

    private ImportReport ReportCreatedDaysAgo(double days)
    {
        var issue = new NewImportIssue(2, ImportIssueStatus.Invalid, "email", "inválido", "A", "x", "55", "11987654321");
        var report = ImportReport.Create("a.csv", 1, 0, 0, [issue], _clock.GetUtcNow() - TimeSpan.FromDays(days));
        _reports.Items.Add(report);
        return report;
    }

    [Fact]
    public async Task Run_RemovesContactsDeletedBeyondTheRestoreWindow()
    {
        var expired = DeletedDaysAgo("11987654321", 31);

        var result = await _service.RunAsync();

        Assert.Equal(1, result.Contacts);
        Assert.DoesNotContain(expired, _contacts.Items);
    }

    [Fact]
    public async Task Run_KeepsContactsStillRestorable_IncludingTheExactLastDay()
    {
        var recent = DeletedDaysAgo("11987654321", 5);
        var lastDay = DeletedDaysAgo("11987654322", 30); // 30 dias exatos ainda restaura

        var result = await _service.RunAsync();

        Assert.Equal(0, result.Contacts);
        Assert.Contains(recent, _contacts.Items);
        Assert.Contains(lastDay, _contacts.Items);
    }

    [Fact]
    public async Task Run_NeverTouchesActiveContacts()
    {
        var active = Contact.Create("Ana", "ana@email.com", Phone.Create("55", "11911112222"));
        _contacts.Items.Add(active);

        await _service.RunAsync();

        Assert.Contains(active, _contacts.Items);
    }

    [Fact]
    public async Task Run_RemovesExpiredImportReportsAndKeepsTheOthers()
    {
        var expired = ReportCreatedDaysAgo(31);
        var valid = ReportCreatedDaysAgo(2);

        var result = await _service.RunAsync();

        Assert.Equal(1, result.ImportReports);
        Assert.DoesNotContain(expired, _reports.Items);
        Assert.Contains(valid, _reports.Items);
    }

    [Fact]
    public async Task Run_UsesTheClock_SoAContactBecomesPurgeableAsTimePasses()
    {
        var contact = DeletedDaysAgo("11987654321", 10);
        Assert.Equal(0, (await _service.RunAsync()).Contacts);

        _clock.Advance(TimeSpan.FromDays(21)); // agora fazem 31 dias

        Assert.Equal(1, (await _service.RunAsync()).Contacts);
        Assert.DoesNotContain(contact, _contacts.Items);
    }

    [Fact]
    public async Task Run_WithNothingToDo_ReturnsZeros_AndIsRepeatable()
    {
        Assert.Equal(new PurgeResult(0, 0), await _service.RunAsync());
        Assert.Equal(new PurgeResult(0, 0), await _service.RunAsync());
    }
}
