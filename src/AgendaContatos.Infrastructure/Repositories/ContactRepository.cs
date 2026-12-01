using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Repositories;

internal sealed class ContactRepository(AppDbContext db) : IContactRepository
{
    // Codigos do SQL Server para violacao de indice unico (2601) e de constraint unique (2627).
    private const int DuplicateIndexError = 2601;
    private const int DuplicateKeyError = 2627;

    public async Task AddAsync(Contact contact, CancellationToken ct = default)
        => await db.Contacts.AddAsync(contact, ct);

    public Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => db.Contacts.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> ExistsActiveWithPhoneAsync(string normalizedPhone, CancellationToken ct = default)
        => db.Contacts.AnyAsync(
            c => c.DeletedAt == null && (c.Phone.CountryCode + c.Phone.NationalNumber) == normalizedPhone, ct);

    public Task<bool> ExistsOtherActiveWithPhoneAsync(string normalizedPhone, Guid exceptId, CancellationToken ct = default)
        => db.Contacts.AnyAsync(
            c => c.Id != exceptId && c.DeletedAt == null
                 && (c.Phone.CountryCode + c.Phone.NationalNumber) == normalizedPhone, ct);

    public async Task<IReadOnlyList<Contact>> ListDeletedAsync(CancellationToken ct = default)
        => await db.Contacts.AsNoTracking().Where(c => c.DeletedAt != null).OrderByDescending(c => c.DeletedAt).ToListAsync(ct);

    public async Task<IReadOnlyDictionary<string, Contact>> GetActiveByPhonesAsync(
        IReadOnlyCollection<Phone> phones, CancellationToken ct = default)
    {
        var found = new Dictionary<string, Contact>();

        // Uma consulta por DDI, filtrando pelas MESMAS colunas do indice unico (DDI + numero),
        // para o SQL Server poder usa-lo em vez de varrer a tabela.
        foreach (var group in phones.GroupBy(p => p.CountryCode))
        {
            var countryCode = group.Key;
            var numbers = group.Select(p => p.NationalNumber).Distinct().ToList();

            var contacts = await db.Contacts.AsNoTracking()
                .Where(c => c.DeletedAt == null
                            && c.Phone.CountryCode == countryCode
                            && numbers.Contains(c.Phone.NationalNumber))
                .ToListAsync(ct);

            foreach (var contact in contacts)
                found[contact.Phone.Normalized] = contact;
        }

        return found;
    }

    public async Task<IReadOnlyList<Contact>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
        => await db.Contacts.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(ct);

    public Task<int> DeleteDeletedByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
        => db.Contacts.Where(c => ids.Contains(c.Id) && c.DeletedAt != null).ExecuteDeleteAsync(ct);

    public Task<int> DeletePurgeableAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        // Mesma regra de Contact.IsPurgeable (now - DeletedAt > janela), escrita de forma que o banco consiga avaliar.
        var limit = now - Contact.RestoreWindow;
        return db.Contacts.Where(c => c.DeletedAt != null && c.DeletedAt < limit).ExecuteDeleteAsync(ct);
    }

    public void ResetTracking() => db.ChangeTracker.Clear();

    public async Task<IReadOnlyList<Contact>> ListActiveAsync(CancellationToken ct = default)
        => await db.Contacts.AsNoTracking().Where(c => c.DeletedAt == null).OrderBy(c => c.Name).ToListAsync(ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateIndexError or DuplicateKeyError })
        {
            // Corrida: duas requisicoes passaram na verificacao do service; o indice barrou a segunda.
            var phone = ex.Entries.Select(e => e.Entity).OfType<Contact>().FirstOrDefault()?.Phone.Normalized ?? string.Empty;
            throw new PhoneAlreadyRegisteredException(phone);
        }
    }
}
