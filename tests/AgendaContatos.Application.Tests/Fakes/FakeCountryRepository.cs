using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Application.Tests.Fakes;

public sealed class FakeCountryRepository(params string[] validCodes) : ICountryRepository
{
    public Task<bool> CountryCodeExistsAsync(string countryCode, CancellationToken ct = default)
        => Task.FromResult(validCodes.Contains(countryCode));

    public Task<IReadOnlyList<CountryDto>> ListAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<CountryDto>>(
            validCodes.Select(c => new CountryDto("XX", $"Pais {c}", c)).ToList());
}
