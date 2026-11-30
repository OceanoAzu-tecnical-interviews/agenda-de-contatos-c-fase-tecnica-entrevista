namespace AgendaContatos.Infrastructure.Persistence.Entities;

/// <summary>Pais e DDI valido. Dado de referencia (somente leitura em runtime).</summary>
public sealed class Country
{
    public Country(string iso2, string name, string countryCode)
    {
        Iso2 = iso2;
        Name = name;
        CountryCode = countryCode;
    }

    public string Iso2 { get; private set; }
    public string Name { get; private set; }
    public string CountryCode { get; private set; }
}
