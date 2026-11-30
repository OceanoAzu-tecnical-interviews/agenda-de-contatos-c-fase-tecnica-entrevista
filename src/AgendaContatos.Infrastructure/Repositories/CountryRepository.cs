using AgendaContatos.Application.Contacts;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Repositories;

internal sealed class CountryRepository(AppDbContext db) : ICountryRepository
{
    public Task<bool> CountryCodeExistsAsync(string countryCode, CancellationToken ct = default)
        => db.Countries.AsNoTracking().AnyAsync(c => c.CountryCode == countryCode, ct);

    public async Task<IReadOnlyList<CountryDto>> ListAsync(CancellationToken ct = default)
        => await db.Countries.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CountryDto(c.Iso2, c.Name, c.CountryCode))
            .ToListAsync(ct);
}
