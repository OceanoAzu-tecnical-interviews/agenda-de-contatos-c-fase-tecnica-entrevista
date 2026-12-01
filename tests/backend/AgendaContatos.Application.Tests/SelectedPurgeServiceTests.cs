using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Purge;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Application.Auth;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Tests;

public class SelectedPurgeServiceTests
{
    private const string Password = "Senha_Forte_1";

    private readonly FakeContactRepository _contacts = new();
    private readonly FakeImportReportRepository _reports;
    private readonly FakeUserRepository _users = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly SelectedPurgeService _service;

    public SelectedPurgeServiceTests()
    {
        _reports = new FakeImportReportRepository(_contacts);
        var hasher = new FakePasswordHasher();
        new UserSeeder(_users, hasher, _clock)
            .EnsureAsync(new SeedUser("admin", Password, "Administrador", "admin@agenda.local", UserRole.Admin))
            .GetAwaiter().GetResult();
        _service = new SelectedPurgeService(_contacts, _reports, _users, hasher);
    }

    private Contact AddContact(int n, bool deleted)
    {
        var contact = Contact.Create($"Pessoa {n}", $"p{n}@email.com", Phone.Create("55", $"119{n:D8}"));
        if (deleted)
            contact.Delete(_clock.GetUtcNow() - TimeSpan.FromDays(1)); // dentro da janela: ainda restauravel
        _contacts.Items.Add(contact);
        return contact;
    }

    private ImportReport AddReport()
    {
        var issue = new NewImportIssue(2, ImportIssueStatus.Invalid, "email", "inválido", "A", "x", "55", "11987654321");
        var report = ImportReport.Create("a.csv", 1, 0, 0, [issue], _clock.GetUtcNow());
        _reports.Items.Add(report);
        return report;
    }

    private static PurgeSelectedRequest Req(IEnumerable<Guid>? contacts = null, IEnumerable<Guid>? reports = null, string? password = Password)
        => new(contacts?.ToList(), reports?.ToList(), password);

    [Fact]
    public async Task Purge_DeletesTheSelectedDeletedContactsAndReports_EvenInsideTheRestoreWindow()
    {
        var gone = AddContact(1, deleted: true);
        var kept = AddContact(2, deleted: true);
        var active = AddContact(3, deleted: false);
        var report = AddReport();
        var otherReport = AddReport();

        var result = await _service.PurgeAsync("admin", Req([gone.Id], [report.Id]));

        Assert.Equal(new PurgeResult(1, 1), result);
        Assert.Equal(new[] { kept.Id, active.Id }, _contacts.Items.Select(c => c.Id));
        Assert.Equal(otherReport.Id, Assert.Single(_reports.Items).Id);
    }

    [Theory]
    [InlineData("senha-errada")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Purge_WithWrongOrMissingPassword_ThrowsInvalidCredentials_AndDeletesNothing(string? password)
    {
        var contact = AddContact(1, deleted: true);
        var report = AddReport();

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _service.PurgeAsync("admin", Req([contact.Id], [report.Id], password)));

        Assert.Single(_contacts.Items);
        Assert.Single(_reports.Items);
    }

    [Fact]
    public async Task Purge_ForALoginThatNoLongerExists_ThrowsInvalidCredentials()
    {
        var contact = AddContact(1, deleted: true);

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _service.PurgeAsync("fantasma", Req([contact.Id])));

        Assert.Single(_contacts.Items);
    }

    [Fact]
    public async Task Purge_WithAnActiveContactInTheList_Throws_AndDeletesNothingNotEvenTheValidOnes()
    {
        var deleted = AddContact(1, deleted: true);
        var active = AddContact(2, deleted: false);
        var report = AddReport();

        await Assert.ThrowsAsync<InvalidContactOperationException>(
            () => _service.PurgeAsync("admin", Req([deleted.Id, active.Id], [report.Id])));

        Assert.Equal(2, _contacts.Items.Count);
        Assert.Single(_reports.Items);
    }

    [Fact]
    public async Task Purge_WrongPasswordIsCheckedBeforeTheActiveRule_SoItDoesNotLeakWhichContactsAreActive()
    {
        var active = AddContact(1, deleted: false);

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _service.PurgeAsync("admin", Req([active.Id], password: "errada")));
    }

    [Fact]
    public async Task Purge_IgnoresIdsThatNoLongerExist_AndCountsOnlyWhatWasDeleted()
    {
        var contact = AddContact(1, deleted: true);

        var result = await _service.PurgeAsync("admin", Req([contact.Id, Guid.NewGuid()], [Guid.NewGuid()]));

        Assert.Equal(new PurgeResult(1, 0), result);
    }

    [Fact]
    public async Task Purge_AcceptsExactlyTheLimit_CountingDuplicatesOnce()
    {
        var ids = Enumerable.Range(1, SelectedPurgeService.MaxItems).Select(n => AddContact(n, deleted: true).Id).ToList();
        ids.Add(ids[0]); // repetido: nao conta de novo

        var result = await _service.PurgeAsync("admin", Req(ids));

        Assert.Equal(SelectedPurgeService.MaxItems, result.Contacts);
    }

    [Fact]
    public async Task Purge_OverTheLimitCountingContactsAndReportsTogether_IsRejected_AndDeletesNothing()
    {
        var contacts = Enumerable.Range(1, SelectedPurgeService.MaxItems).Select(n => AddContact(n, deleted: true).Id).ToList();
        var report = AddReport();

        await Assert.ThrowsAsync<InvalidPurgeRequestException>(
            () => _service.PurgeAsync("admin", Req(contacts, [report.Id])));

        Assert.Equal(SelectedPurgeService.MaxItems, _contacts.Items.Count);
        Assert.Single(_reports.Items);
    }

    [Fact]
    public async Task Purge_WithNothingSelected_IsRejected()
    {
        await Assert.ThrowsAsync<InvalidPurgeRequestException>(() => _service.PurgeAsync("admin", Req()));
        await Assert.ThrowsAsync<InvalidPurgeRequestException>(() => _service.PurgeAsync("admin", new(null, null, Password)));
    }
}
