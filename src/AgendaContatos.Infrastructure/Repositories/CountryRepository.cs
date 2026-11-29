using AgendaContatos.Application.Contacts;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Repositories;

internal sealed class CountryRepository(AppDbContext db) : ICountryRepository
{
    public Task<bool> CountryCodeExistsAsync(string countryCode, CancellationToken ct = default)
        => db.Countries.AsNoTracking().AnyAsync(c => c.CountryCode == countryCode, ct);
}
