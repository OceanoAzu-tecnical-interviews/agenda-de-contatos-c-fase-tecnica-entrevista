using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Tests.Fakes;

/// <summary>
/// Repositorio em memoria que imita o EF: AddAsync so "pendura" o contato e o SaveChangesAsync e quem grava.
/// <see cref="RaceOnPhones"/> simula a corrida: outra requisicao ocupou o telefone depois da verificacao,
/// entao o indice unico recusa a gravacao.
/// </summary>
public sealed class FakeContactRepository : IContactRepository
{
    private readonly List<Contact> _pending = [];

    /// <summary>Contatos ja gravados.</summary>
    public List<Contact> Items { get; } = [];

    public HashSet<string> RaceOnPhones { get; } = [];

    public int SaveCalls { get; private set; }

    public Task AddAsync(Contact contact, CancellationToken ct = default)
    {
        _pending.Add(contact);
        return Task.CompletedTask;
    }

    public Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));

    public Task<bool> ExistsActiveWithPhoneAsync(string normalizedPhone, CancellationToken ct = default)
        => Task.FromResult(Items.Any(c => !c.IsDeleted && c.Phone.Normalized == normalizedPhone));

    public Task<bool> ExistsOtherActiveWithPhoneAsync(string normalizedPhone, Guid exceptId, CancellationToken ct = default)
        => Task.FromResult(Items.Any(c => c.Id != exceptId && !c.IsDeleted && c.Phone.Normalized == normalizedPhone));

    public Task<IReadOnlyList<Contact>> ListDeletedAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Contact>>(Items.Where(c => c.IsDeleted).OrderByDescending(c => c.DeletedAt).ToList());

    public Task<IReadOnlyDictionary<string, Contact>> GetActiveByPhonesAsync(
        IReadOnlyCollection<Phone> phones, CancellationToken ct = default)
    {
        var wanted = phones.Select(p => p.Normalized).ToHashSet();
        IReadOnlyDictionary<string, Contact> found = Items
            .Where(c => !c.IsDeleted && wanted.Contains(c.Phone.Normalized))
            .ToDictionary(c => c.Phone.Normalized);
        return Task.FromResult(found);
    }

    public Task<IReadOnlyList<Contact>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Contact>>(Items.Where(c => ids.Contains(c.Id)).ToList());

    public Task<int> DeleteDeletedByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
        => Task.FromResult(Items.RemoveAll(c => ids.Contains(c.Id) && c.IsDeleted));

    public Task<int> DeletePurgeableAsync(DateTimeOffset now, CancellationToken ct = default)
        => Task.FromResult(Items.RemoveAll(c => c.IsPurgeable(now)));

    public void ResetTracking() => _pending.Clear();

    public Task<IReadOnlyList<Contact>> ListActiveAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Contact>>(Items.Where(c => !c.IsDeleted).ToList());

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCalls++;

        var clash = _pending.FirstOrDefault(c => RaceOnPhones.Contains(c.Phone.Normalized));
        if (clash is not null)
            throw new PhoneAlreadyRegisteredException(clash.Phone.Normalized);

        Items.AddRange(_pending);
        _pending.Clear();
        return Task.CompletedTask;
    }
}
