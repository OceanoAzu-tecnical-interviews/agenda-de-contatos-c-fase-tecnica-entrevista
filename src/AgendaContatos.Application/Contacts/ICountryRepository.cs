namespace AgendaContatos.Application.Contacts;

/// <summary>Consulta a tabela de paises/DDIs validos.</summary>
public interface ICountryRepository
{
    Task<bool> CountryCodeExistsAsync(string countryCode, CancellationToken ct = default);
}
