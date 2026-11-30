using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Contacts;

/// <summary>
/// Orquestra os casos de uso. Regras de negocio ficam no dominio; aqui ficam as
/// que dependem de dados externos (telefone ja usado, DDI existente) e o relogio.
/// </summary>
public sealed class ContactService(
    IContactRepository contacts,
    ICountryRepository countries,
    TimeProvider clock)
{
    public async Task<ContactDto> CreateAsync(CreateContactRequest request, CancellationToken ct = default)
    {
        var contact = await BuildNewContactAsync(request, ct);

        await contacts.AddAsync(contact, ct);
        await contacts.SaveChangesAsync(ct);

        return ContactDto.From(contact);
    }

    /// <summary>
    /// Valida e monta um contato novo SEM gravar (DDI existe, telefone livre, nome e e-mail normalizados).
    /// Existe para quem precisa gravar o contato junto com outra coisa na mesma transacao (correcao de importacao);
    /// as regras continuam num lugar so.
    /// </summary>
    public async Task<Contact> BuildNewContactAsync(CreateContactRequest request, CancellationToken ct = default)
    {
        var phone = await BuildPhoneAsync(request.CountryCode, request.PhoneNumber, ct);
        await EnsurePhoneIsFreeAsync(phone, ct);

        return Contact.Create(request.Name, request.Email, phone);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var contact = await GetOrThrowAsync(id, ct);

        contact.Delete(clock.GetUtcNow());

        await contacts.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Se o telefone do contato foi ocupado enquanto ele estava excluido, lanca
    /// <see cref="PhoneAlreadyRegisteredException"/> e o chamador reenvia com um telefone novo.
    /// </summary>
    public async Task<ContactDto> RestoreAsync(
        Guid id, string? newCountryCode = null, string? newPhoneNumber = null, CancellationToken ct = default)
    {
        var contact = await GetOrThrowAsync(id, ct);
        var now = clock.GetUtcNow();

        Phone? newPhone = newPhoneNumber is null
            ? null
            : await BuildPhoneAsync(newCountryCode ?? string.Empty, newPhoneNumber, ct);

        // So checa conflito se a restauracao for possivel; fora da janela, o dominio
        // devolve o erro certo ("prazo expirado") em vez de um conflito enganoso.
        if (contact.IsRestorable(now))
            await EnsurePhoneIsFreeAsync(newPhone ?? contact.Phone, ct);

        contact.Restore(now, newPhone);

        await contacts.SaveChangesAsync(ct);

        return ContactDto.From(contact);
    }

    public async Task<IReadOnlyList<ContactDto>> ListAsync(CancellationToken ct = default)
    {
        var active = await contacts.ListActiveAsync(ct);
        return active.Select(ContactDto.From).ToList();
    }

    private async Task<Phone> BuildPhoneAsync(string countryCode, string number, CancellationToken ct)
    {
        var phone = Phone.Create(countryCode, number);

        if (!await countries.CountryCodeExistsAsync(phone.CountryCode, ct))
            throw new InvalidPhoneException($"Código de país '{phone.CountryCode}' não existe.");

        return phone;
    }

    private async Task EnsurePhoneIsFreeAsync(Phone phone, CancellationToken ct)
    {
        if (await contacts.ExistsActiveWithPhoneAsync(phone.Normalized, ct))
            throw new PhoneAlreadyRegisteredException(phone.Normalized);
    }

    private async Task<Contact> GetOrThrowAsync(Guid id, CancellationToken ct)
        => await contacts.GetByIdAsync(id, ct) ?? throw new ContactNotFoundException(id);
}
