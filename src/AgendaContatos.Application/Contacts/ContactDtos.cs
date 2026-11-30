using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Contacts;

public sealed record CreateContactRequest(string Name, string Email, string CountryCode, string PhoneNumber);

public sealed record ContactDto(
    Guid Id,
    string Name,
    string Email,
    string CountryCode,
    string NationalNumber,
    string PhoneNormalized,
    DateTimeOffset? DeletedAt)
{
    public static ContactDto From(Contact contact) => new(
        contact.Id,
        contact.Name,
        contact.Email,
        contact.Phone.CountryCode,
        contact.Phone.NationalNumber,
        contact.Phone.Normalized,
        contact.DeletedAt);
}
