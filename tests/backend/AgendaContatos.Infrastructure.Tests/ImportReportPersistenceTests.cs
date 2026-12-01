using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Import;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure.Tests;

[Collection(SqlServerCollection.Name)]
public class ImportReportPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly SqlServerFixture _fixture;

    public ImportReportPersistenceTests(SqlServerFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => _fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static NewImportIssue Invalid(int line) =>
        new(line, ImportIssueStatus.Invalid, "email", "E-mail inválido.", "Maria", "sem-arroba", "55", "11987654321");

    private static NewImportIssue Conflict(int line) =>
        new(line, ImportIssueStatus.Conflict, "phone", "Telefone já cadastrado.", "Joao", "joao@email.com", "55", "21999998888");

    private static ImportReport NewReport(DateTimeOffset createdAt, params NewImportIssue[] issues)
        => ImportReport.Create("contatos.csv", 10, 6, 1, issues, createdAt);

    /// <summary>Cada operacao num escopo proprio, como uma requisicao HTTP real.</summary>
    private async Task InScopeAsync(Func<IServiceProvider, Task> action)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    private async Task<Guid> SaveReportAsync(ImportReport report)
    {
        await InScopeAsync(async sp =>
        {
            var repo = sp.GetRequiredService<IImportReportRepository>();
            await repo.AddAsync(report);
            await repo.SaveChangesAsync();
        });
        return report.Id;
    }

    private async Task<int> CountReportsAsync()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ImportReports.CountAsync();
    }

    private async Task<int> CountIssuesAsync()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<ImportIssue>().CountAsync();
    }

    [Fact]
    public async Task Report_RoundTrips_WithIssuesAndRawValues()
    {
        var id = await SaveReportAsync(NewReport(Now, Invalid(2), Conflict(7)));

        await InScopeAsync(async sp =>
        {
            var loaded = await sp.GetRequiredService<IImportReportRepository>().GetByIdAsync(id);

            Assert.NotNull(loaded);
            Assert.Equal("contatos.csv", loaded.FileName);
            Assert.Equal(Now.AddDays(30), loaded.ExpiresAt);
            Assert.Equal(10, loaded.TotalRows);
            Assert.Equal(1, loaded.Invalid);
            Assert.Equal(1, loaded.Conflicts);
            Assert.Equal(2, loaded.Issues.Count);

            var invalid = loaded.Issues.Single(i => i.Line == 2);
            Assert.Equal(ImportIssueStatus.Invalid, invalid.Status);
            Assert.Equal("email", invalid.Field);
            Assert.Equal("sem-arroba", invalid.RawEmail);
            Assert.Equal("11987654321", invalid.RawPhoneNumber);
        });
    }

    [Fact]
    public async Task Status_IsStoredAsReadableText()
    {
        await SaveReportAsync(NewReport(Now, Invalid(2), Conflict(7)));

        await using var scope = _fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var statuses = await db.Database.SqlQueryRaw<string>("SELECT Status AS [Value] FROM ImportIssues ORDER BY Line").ToListAsync();

        Assert.Equal(new[] { "Invalid", "Conflict" }, statuses);
    }

    [Fact]
    public async Task ResolveIssue_PersistsTheErasureOfPersonalData()
    {
        var report = NewReport(Now, Invalid(2), Conflict(7));
        var id = await SaveReportAsync(report);
        var issueId = report.Issues[0].Id;
        var contactId = Guid.NewGuid();

        await InScopeAsync(async sp =>
        {
            var repo = sp.GetRequiredService<IImportReportRepository>();
            var loaded = (await repo.GetByIdAsync(id))!;
            loaded.ResolveIssue(issueId, contactId, Now.AddDays(1));
            await repo.SaveChangesAsync();
        });

        await InScopeAsync(async sp =>
        {
            var loaded = (await sp.GetRequiredService<IImportReportRepository>().GetByIdAsync(id))!;
            var resolved = loaded.Issues.Single(i => i.Id == issueId);

            Assert.Equal(ImportIssueStatus.Resolved, resolved.Status);
            Assert.Equal(contactId, resolved.ContactId);
            Assert.Null(resolved.RawEmail);
            Assert.Null(resolved.RawName);
            Assert.Null(resolved.RawPhoneNumber);
            Assert.Equal(7, loaded.Imported);
            Assert.Equal("joao@email.com", loaded.Issues.Single(i => i.Line == 7).RawEmail); // a outra segue intacta
        });
    }

    [Fact]
    public async Task ResolvingAnIssue_AndCreatingTheContact_IsOneTransaction()
    {
        var report = NewReport(Now, Invalid(2));
        var id = await SaveReportAsync(report);
        var issueId = report.Issues[0].Id;
        var contact = Contact.Create("Maria", "maria@email.com", Phone.Create("55", "11987654321"));

        await InScopeAsync(async sp =>
        {
            var reports = sp.GetRequiredService<IImportReportRepository>();
            var contacts = sp.GetRequiredService<IContactRepository>();

            var loaded = (await reports.GetByIdAsync(id))!;
            await contacts.AddAsync(contact);
            loaded.ResolveIssue(issueId, contact.Id, Now);
            await reports.SaveChangesAsync(); // um SaveChanges grava os dois
        });

        await InScopeAsync(async sp =>
        {
            Assert.NotNull(await sp.GetRequiredService<IContactRepository>().GetByIdAsync(contact.Id));
            var loaded = (await sp.GetRequiredService<IImportReportRepository>().GetByIdAsync(id))!;
            Assert.False(loaded.HasOpenIssues);
        });
    }

    [Fact]
    public async Task WhenTheContactIsRefusedByTheUniqueIndex_TheIssueStaysOpen()
    {
        // Telefone ja ocupado: o INSERT do contato falha e a resolucao da linha tem que voltar junto.
        await InScopeAsync(async sp =>
        {
            var contacts = sp.GetRequiredService<IContactRepository>();
            await contacts.AddAsync(Contact.Create("Existente", "existente@email.com", Phone.Create("55", "11987654321")));
            await contacts.SaveChangesAsync();
        });
        var report = NewReport(Now, Invalid(2));
        var id = await SaveReportAsync(report);
        var issueId = report.Issues[0].Id;

        await InScopeAsync(async sp =>
        {
            var reports = sp.GetRequiredService<IImportReportRepository>();
            var contacts = sp.GetRequiredService<IContactRepository>();
            var loaded = (await reports.GetByIdAsync(id))!;
            var duplicate = Contact.Create("Maria", "maria@email.com", Phone.Create("55", "11987654321"));

            await contacts.AddAsync(duplicate);
            loaded.ResolveIssue(issueId, duplicate.Id, Now);

            await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(() => contacts.SaveChangesAsync());
        });

        await InScopeAsync(async sp =>
        {
            var loaded = (await sp.GetRequiredService<IImportReportRepository>().GetByIdAsync(id))!;
            var issue = loaded.Issues.Single();
            Assert.True(issue.IsOpen);
            Assert.Equal("sem-arroba", issue.RawEmail); // dado pessoal NAO foi apagado: nada foi gravado
            Assert.Equal(6, loaded.Imported);
        });
    }

    [Fact]
    public async Task Remove_DeletesTheReportAndItsIssues()
    {
        var id = await SaveReportAsync(NewReport(Now, Invalid(2), Conflict(7)));
        Assert.Equal(2, await CountIssuesAsync());

        await InScopeAsync(async sp =>
        {
            var repo = sp.GetRequiredService<IImportReportRepository>();
            repo.Remove((await repo.GetByIdAsync(id))!);
            await repo.SaveChangesAsync();
        });

        Assert.Equal(0, await CountReportsAsync());
        Assert.Equal(0, await CountIssuesAsync());
    }

    [Fact]
    public async Task DeleteExpired_RemovesOnlyExpiredReports_AndTheirIssues()
    {
        var old = NewReport(Now.AddDays(-40), Invalid(2), Invalid(3));   // expirou ha 10 dias
        var fresh = NewReport(Now, Invalid(2));
        await SaveReportAsync(old);
        await SaveReportAsync(fresh);

        var deleted = 0;
        await InScopeAsync(async sp =>
            deleted = await sp.GetRequiredService<IImportReportRepository>().DeleteExpiredAsync(Now));

        Assert.Equal(1, deleted);
        Assert.Equal(1, await CountReportsAsync());
        Assert.Equal(1, await CountIssuesAsync()); // as 2 linhas do vencido saíram em cascata

        await InScopeAsync(async sp =>
        {
            var repo = sp.GetRequiredService<IImportReportRepository>();
            Assert.Null(await repo.GetByIdAsync(old.Id));
            Assert.NotNull(await repo.GetByIdAsync(fresh.Id));
        });
    }

    [Fact]
    public async Task DeleteExpired_KeepsAReportOnItsLastDay()
    {
        await SaveReportAsync(NewReport(Now.AddDays(-30), Invalid(2))); // vence exatamente em "Now"

        var deleted = 0;
        await InScopeAsync(async sp =>
            deleted = await sp.GetRequiredService<IImportReportRepository>().DeleteExpiredAsync(Now));

        Assert.Equal(0, deleted);
    }

    [Fact]
    public async Task LongRawValues_AreCutAtTheLimit_AndStillPersist()
    {
        var huge = new string('x', 5000);
        var issue = new NewImportIssue(2, ImportIssueStatus.Invalid, "name", huge, huge, huge, huge, huge);
        var id = await SaveReportAsync(NewReport(Now, issue));

        await InScopeAsync(async sp =>
        {
            var stored = (await sp.GetRequiredService<IImportReportRepository>().GetByIdAsync(id))!.Issues.Single();
            Assert.Equal(ImportReport.MaxStoredLength, stored.RawName!.Length);
            Assert.Equal(ImportReport.MaxStoredLength, stored.Message.Length);
        });
    }
}
