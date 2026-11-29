using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Application.Tests;

public class ContactServiceTests
{
    private readonly FakeContactRepository _contacts = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly ContactService _service;

    public ContactServiceTests()
    {
        _service = new ContactService(_contacts, new FakeCountryRepository("55", "351"), _clock);
    }

    private static CreateContactRequest Maria(string phone = "(11) 98765-4321")
        => new("Maria Silva", "maria@email.com", "55", phone);

    private static CreateContactRequest Joao(string phone = "(21) 99999-8888")
        => new("Joao Souza", "joao@email.com", "55", phone);

    [Fact]
    public async Task Create_PersistsContactWithNormalizedPhone()
    {
        var dto = await _service.CreateAsync(Maria());

        Assert.Equal("5511987654321", dto.PhoneNormalized);
        Assert.Single(_contacts.Items);
    }

    [Fact]
    public async Task Create_SamePhoneWithDifferentFormatting_IsRejected()
    {
        await _service.CreateAsync(Maria("(11) 98765-4321"));

        await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(
            () => _service.CreateAsync(Joao("11987654321")));
        Assert.Single(_contacts.Items);
    }

    [Fact]
    public async Task Create_SamePhoneOfDeletedContact_IsAllowed()
    {
        var first = await _service.CreateAsync(Maria());
        await _service.DeleteAsync(first.Id);

        var second = await _service.CreateAsync(Joao("11987654321"));

        Assert.Equal("5511987654321", second.PhoneNormalized);
    }

    [Fact]
    public async Task Create_UnknownCountryCode_IsRejected()
    {
        var request = new CreateContactRequest("Maria", "maria@email.com", "49", "1512 3456789");

        await Assert.ThrowsAsync<InvalidPhoneException>(() => _service.CreateAsync(request));
        Assert.Empty(_contacts.Items);
    }

    [Fact]
    public async Task Delete_UsesClockAndHidesContactFromList()
    {
        var dto = await _service.CreateAsync(Maria());

        await _service.DeleteAsync(dto.Id);

        Assert.Equal(_clock.GetUtcNow(), _contacts.Items.Single().DeletedAt);
        Assert.Empty(await _service.ListAsync());
    }

    [Fact]
    public async Task Delete_UnknownId_ThrowsNotFound()
    {
        await Assert.ThrowsAsync<ContactNotFoundException>(() => _service.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Restore_WithoutConflict_ReactivatesContact()
    {
        var dto = await _service.CreateAsync(Maria());
        await _service.DeleteAsync(dto.Id);
        _clock.Advance(TimeSpan.FromDays(5));

        var restored = await _service.RestoreAsync(dto.Id);

        Assert.Null(restored.DeletedAt);
        Assert.Single(await _service.ListAsync());
    }

    [Fact]
    public async Task Restore_PhoneTakenByAnotherActiveContact_ThrowsConflict()
    {
        var maria = await _service.CreateAsync(Maria());
        await _service.DeleteAsync(maria.Id);
        await _service.CreateAsync(Joao("11987654321")); // outro contato ocupa o numero

        await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(() => _service.RestoreAsync(maria.Id));
        Assert.True(_contacts.Items.Single(c => c.Id == maria.Id).IsDeleted);
    }

    [Fact]
    public async Task Restore_WithNewPhone_ResolvesConflict()
    {
        var maria = await _service.CreateAsync(Maria());
        await _service.DeleteAsync(maria.Id);
        await _service.CreateAsync(Joao("11987654321"));

        var restored = await _service.RestoreAsync(maria.Id, "55", "(31) 98888-7777");

        Assert.Equal("5531988887777", restored.PhoneNormalized);
        Assert.Null(restored.DeletedAt);
    }

    [Fact]
    public async Task Restore_WithNewPhoneAlsoTaken_ThrowsConflict()
    {
        var maria = await _service.CreateAsync(Maria());
        await _service.DeleteAsync(maria.Id);
        await _service.CreateAsync(Joao("11987654321"));

        await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(
            () => _service.RestoreAsync(maria.Id, "55", "11987654321"));
    }

    [Fact]
    public async Task Restore_AfterWindow_ThrowsWindowExpiredEvenIfPhoneIsTaken()
    {
        var maria = await _service.CreateAsync(Maria());
        await _service.DeleteAsync(maria.Id);
        await _service.CreateAsync(Joao("11987654321"));
        _clock.Advance(TimeSpan.FromDays(31));

        await Assert.ThrowsAsync<InvalidContactOperationException>(() => _service.RestoreAsync(maria.Id));
    }

    [Fact]
    public async Task List_ReturnsOnlyActiveContacts()
    {
        var maria = await _service.CreateAsync(Maria());
        await _service.CreateAsync(Joao());
        await _service.DeleteAsync(maria.Id);

        var list = await _service.ListAsync();

        Assert.Single(list);
        Assert.Equal("joao@email.com", list[0].Email);
    }
}
