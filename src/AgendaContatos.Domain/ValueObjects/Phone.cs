namespace AgendaContatos.Domain.ValueObjects;

// Esqueleto: a implementacao vem no proximo commit (TDD).
public sealed record Phone
{
    public string CountryCode { get; }
    public string NationalNumber { get; }
    public string Normalized => CountryCode + NationalNumber;

    private Phone(string countryCode, string nationalNumber)
    {
        CountryCode = countryCode;
        NationalNumber = nationalNumber;
    }

    public static Phone Create(string countryCode, string number)
        => throw new NotImplementedException();
}
