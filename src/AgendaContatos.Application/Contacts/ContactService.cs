namespace AgendaContatos.Application.Contacts;

// Esqueleto: a implementacao vem no proximo commit (TDD).
public sealed class ContactService
{
    public ContactService(IContactRepository contacts, ICountryRepository countries, TimeProvider clock)
    {
    }

    public Task<ContactDto> CreateAsync(CreateContactRequest request, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task<ContactDto> RestoreAsync(
        Guid id, string? newCountryCode = null, string? newPhoneNumber = null, CancellationToken ct = default)
        => throw new NotImplementedException();

    public Task<IReadOnlyList<ContactDto>> ListAsync(CancellationToken ct = default)
        => throw new NotImplementedException();
}
