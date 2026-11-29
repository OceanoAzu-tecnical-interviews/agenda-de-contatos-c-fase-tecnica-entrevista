using AgendaContatos.Application.Contacts;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Tests.Fakes;

public sealed class FakeContactRepository : IContactRepository
{
    public List<Contact> Items { get; } = [];

    public Task AddAsync(Contact contact, CancellationToken ct = default)
    {
        Items.Add(contact);
        return Task.CompletedTask;
    }

    public Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public Task<bool> ExistsActiveWithPhoneAsync(string normalizedPhone, CancellationToken ct = default)
        => Task.FromResult(Items.Any(c => !c.IsDeleted && c.Phone.Normalized == normalizedPhone));

    public Task<IReadOnlyList<Contact>> ListActiveAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Contact>>(Items.Where(c => !c.IsDeleted).ToList());

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}
