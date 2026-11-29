namespace AgendaContatos.Application.Contacts;

public sealed record CountryDto(string Iso2, string Name, string CountryCode);

/// <summary>Consulta a tabela de paises/DDIs validos.</summary>
public interface ICountryRepository
{
    Task<bool> CountryCodeExistsAsync(string countryCode, CancellationToken ct = default);

    Task<IReadOnlyList<CountryDto>> ListAsync(CancellationToken ct = default);
}
