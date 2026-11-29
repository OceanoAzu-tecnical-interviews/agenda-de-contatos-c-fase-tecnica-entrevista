using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.ValueObjects;

/// <summary>
/// Telefone normalizado: DDI + numero nacional, apenas digitos (formato E.164 sem "+").
/// A identidade do telefone e o <see cref="Normalized"/>; a formatacao digitada nao importa.
/// </summary>
public sealed record Phone
{
    private const string BrazilCountryCode = "55";
    private const int MinTotalDigits = 8;
    private const int MaxTotalDigits = 15; // limite do E.164

    // Os 10 paises aceitos neste desafio. Para aceitar todos, troque por uma lista maior.
    private static readonly HashSet<string> SupportedCountryCodes =
        ["55", "1", "351", "54", "595", "598", "56", "57", "34", "44"];

    // DDDs existentes no Brasil (Anatel).
    private static readonly HashSet<string> BrazilianAreaCodes =
    [
        "11", "12", "13", "14", "15", "16", "17", "18", "19",
        "21", "22", "24", "27", "28",
        "31", "32", "33", "34", "35", "37", "38",
        "41", "42", "43", "44", "45", "46", "47", "48", "49",
        "51", "53", "54", "55",
        "61", "62", "63", "64", "65", "66", "67", "68", "69",
        "71", "73", "74", "75", "77", "79",
        "81", "82", "83", "84", "85", "86", "87", "88", "89",
        "91", "92", "93", "94", "95", "96", "97", "98", "99"
    ];

    public string CountryCode { get; }
    public string NationalNumber { get; }

    /// <summary>Valor persistido e usado na regra de unicidade.</summary>
    public string Normalized => CountryCode + NationalNumber;

    private Phone(string countryCode, string nationalNumber)
    {
        CountryCode = countryCode;
        NationalNumber = nationalNumber;
    }

    public static Phone Create(string countryCode, string number)
    {
        var country = OnlyDigits(countryCode);
        if (!SupportedCountryCodes.Contains(country))
            throw new InvalidPhoneException($"Código de país '{countryCode}' não é suportado.");

        var national = OnlyDigits(number);
        if (national.Length == 0)
            throw new InvalidPhoneException("O número de telefone deve conter dígitos.");

        if (country == BrazilCountryCode)
            ValidateBrazilian(national);
        else
            ValidateTotalLength(country, national);

        return new Phone(country, national);
    }

    private static void ValidateBrazilian(string national)
    {
        // Com 11 digitos e celular (DDD + 9 + 8 digitos); com 10 e fixo (DDD + 8 digitos).
        // Se o usuario repetir o DDI (55 + DDD + numero), o tamanho passa a ser 12 ou 13 e e rejeitado aqui.
        if (national.Length is not (10 or 11))
            throw new InvalidPhoneException("Telefone brasileiro deve ter DDD + 8 ou 9 dígitos (sem o código do país).");

        var areaCode = national[..2];
        if (!BrazilianAreaCodes.Contains(areaCode))
            throw new InvalidPhoneException($"DDD '{areaCode}' não existe.");

        var thirdDigit = national[2];
        var isMobile = national.Length == 11;

        if (isMobile && thirdDigit != '9')
            throw new InvalidPhoneException("Celular deve começar com 9 após o DDD.");

        if (!isMobile && thirdDigit is < '2' or > '5')
            throw new InvalidPhoneException("Telefone fixo deve começar com 2 a 5 após o DDD.");
    }

    private static void ValidateTotalLength(string country, string national)
    {
        var total = country.Length + national.Length;
        if (total is < MinTotalDigits or > MaxTotalDigits)
            throw new InvalidPhoneException($"Telefone deve ter entre {MinTotalDigits} e {MaxTotalDigits} dígitos no total.");
    }

    private static string OnlyDigits(string? value)
        => string.IsNullOrEmpty(value) ? string.Empty : new string(value.Where(char.IsAsciiDigit).ToArray());
}
