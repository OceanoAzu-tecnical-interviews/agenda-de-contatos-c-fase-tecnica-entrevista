using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Application.Tests.Fakes;

public sealed class FakeCountryRepository(params string[] validCodes) : ICountryRepository
{
    public Task<bool> CountryCodeExistsAsync(string countryCode, CancellationToken ct = default)
        => Task.FromResult(validCodes.Contains(countryCode));
}
