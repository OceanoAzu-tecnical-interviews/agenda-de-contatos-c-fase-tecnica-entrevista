using AgendaContatos.Application.Contacts;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure.Tests;

[Collection(SqlServerCollection.Name)]
public class ContactPurgeTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly SqlServerFixture _fixture;

    public ContactPurgeTests(SqlServerFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => _fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Guid> SaveAsync(string phone, DateTimeOffset? deletedAt)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IContactRepository>();

        var contact = Contact.Create("Maria", "maria@email.com", Phone.Create("55", phone));
        if (deletedAt is { } at)
            contact.Delete(at);

        await repo.AddAsync(contact);
        await repo.SaveChangesAsync();
        return contact.Id;
    }

    private async Task<List<Guid>> IdsAsync()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Contacts.Select(c => c.Id).ToListAsync();
    }

    private async Task<int> PurgeAsync()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IContactRepository>().DeletePurgeableAsync(Now);
    }

    [Fact]
    public async Task DeletePurgeable_RemovesPhysicallyOnlyWhatIsBeyondTheWindow()
    {
        var expired = await SaveAsync("11987654321", Now.AddDays(-31));
        var lastDay = await SaveAsync("11987654322", Now.AddDays(-30));           // exatos 30 dias: ainda restaura
        var justOver = await SaveAsync("11987654323", Now.AddDays(-30).AddSeconds(-1)); // 1 segundo alem
        var recent = await SaveAsync("11987654324", Now.AddDays(-1));
        var active = await SaveAsync("11987654325", null);

        var deleted = await PurgeAsync();

        Assert.Equal(2, deleted);
        var left = await IdsAsync();
        Assert.DoesNotContain(expired, left);
        Assert.DoesNotContain(justOver, left);
        Assert.Contains(lastDay, left);
        Assert.Contains(recent, left);
        Assert.Contains(active, left);
    }

    [Fact]
    public async Task DeletePurgeable_FreesNothingElse_AndIsIdempotent()
    {
        await SaveAsync("11987654321", Now.AddDays(-60));

        Assert.Equal(1, await PurgeAsync());
        Assert.Equal(0, await PurgeAsync());
        Assert.Empty(await IdsAsync());
    }
}
