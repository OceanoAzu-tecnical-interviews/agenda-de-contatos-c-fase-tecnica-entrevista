using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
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
