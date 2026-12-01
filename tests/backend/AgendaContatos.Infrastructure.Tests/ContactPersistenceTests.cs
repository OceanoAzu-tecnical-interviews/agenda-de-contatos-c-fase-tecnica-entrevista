using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure.Tests;

[Collection(SqlServerCollection.Name)]
public class ContactPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly SqlServerFixture _fixture;

    public ContactPersistenceTests(SqlServerFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => _fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static Contact NewContact(string name, string number)
        => Contact.Create(name, $"{name.ToLower()}@email.com", Phone.Create("55", number));

    /// <summary>Cada operacao usa um escopo proprio, como uma requisicao HTTP real.</summary>
    private async Task WithRepositoryAsync(Func<IContactRepository, Task> action)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<IContactRepository>());
    }

    private async Task<Guid> AddAsync(Contact contact)
    {
        await WithRepositoryAsync(async repo =>
        {
            await repo.AddAsync(contact);
            await repo.SaveChangesAsync();
        });
        return contact.Id;
    }

    [Fact]
    public async Task Migration_SeedsCountries()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var countries = scope.ServiceProvider.GetRequiredService<ICountryRepository>();

        Assert.True(await countries.CountryCodeExistsAsync("55"));
        Assert.True(await countries.CountryCodeExistsAsync("351"));
        Assert.False(await countries.CountryCodeExistsAsync("999"));
    }

    [Fact]
    public async Task Countries_ListIsOrderedByNameAndIncludesBrazil()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var countries = scope.ServiceProvider.GetRequiredService<ICountryRepository>();

        var list = await countries.ListAsync();

        Assert.True(list.Count > 200);
        Assert.Contains(list, c => c.Iso2 == "BR" && c.CountryCode == "55" && c.Name == "Brasil");
    }

    [Fact]
    public async Task Contact_RoundTrips_WithPhoneValueObject()
    {
        var id = await AddAsync(NewContact("Maria", "(11) 98765-4321"));

        await WithRepositoryAsync(async repo =>
        {
            var loaded = await repo.GetByIdAsync(id);

            Assert.NotNull(loaded);
            Assert.Equal("5511987654321", loaded.Phone.Normalized);
            Assert.Null(loaded.DeletedAt);
        });
    }

    [Fact]
    public async Task UniqueIndex_RejectsTwoActiveContactsWithSamePhone()
    {
        await AddAsync(NewContact("Maria", "11987654321"));

        var ex = await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(
            () => AddAsync(NewContact("Joao", "(11) 98765-4321")));

        Assert.Equal("5511987654321", ex.NormalizedPhone);
    }

    [Fact]
    public async Task UniqueIndex_AllowsSamePhoneWhenOtherContactIsDeleted()
    {
        var maria = NewContact("Maria", "11987654321");
        await AddAsync(maria);
        await WithRepositoryAsync(async repo =>
        {
            var loaded = (await repo.GetByIdAsync(maria.Id))!;
            loaded.Delete(Now);
            await repo.SaveChangesAsync();
        });

        await AddAsync(NewContact("Joao", "11987654321")); // nao deve lancar

        await WithRepositoryAsync(async repo =>
            Assert.Single(await repo.ListActiveAsync()));
    }

    [Fact]
    public async Task UniqueIndex_BlocksRestoreWhenPhoneWasTakenMeanwhile()
    {
        var maria = NewContact("Maria", "11987654321");
        await AddAsync(maria);
        await WithRepositoryAsync(async repo =>
        {
            (await repo.GetByIdAsync(maria.Id))!.Delete(Now);
            await repo.SaveChangesAsync();
        });
        await AddAsync(NewContact("Joao", "11987654321"));

        // Restaura direto no repositorio, sem a checagem do service: so o indice protege.
        await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(() => WithRepositoryAsync(async repo =>
        {
            (await repo.GetByIdAsync(maria.Id))!.Restore(Now.AddDays(1));
            await repo.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Restore_WithNewPhone_PersistsReplacedPhone()
    {
        var maria = NewContact("Maria", "11987654321");
        await AddAsync(maria);
        await WithRepositoryAsync(async repo =>
        {
            (await repo.GetByIdAsync(maria.Id))!.Delete(Now);
            await repo.SaveChangesAsync();
        });

        await WithRepositoryAsync(async repo =>
        {
            (await repo.GetByIdAsync(maria.Id))!.Restore(Now.AddDays(1), Phone.Create("55", "(31) 98888-7777"));
            await repo.SaveChangesAsync();
        });

        await WithRepositoryAsync(async repo =>
        {
            var loaded = (await repo.GetByIdAsync(maria.Id))!;
            Assert.Equal("5531988887777", loaded.Phone.Normalized);
            Assert.Null(loaded.DeletedAt);
        });
    }

    [Fact]
    public async Task ExistsActiveWithPhone_IgnoresDeletedContacts()
    {
        var maria = NewContact("Maria", "11987654321");
        await AddAsync(maria);

        await WithRepositoryAsync(async repo =>
            Assert.True(await repo.ExistsActiveWithPhoneAsync("5511987654321")));

        await WithRepositoryAsync(async repo =>
        {
            (await repo.GetByIdAsync(maria.Id))!.Delete(Now);
            await repo.SaveChangesAsync();
        });

        await WithRepositoryAsync(async repo =>
            Assert.False(await repo.ExistsActiveWithPhoneAsync("5511987654321")));
    }

    [Fact]
    public async Task ConcurrentCreates_WithSamePhone_OnlyOneSucceeds()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(async i =>
        {
            try
            {
                await using var scope = _fixture.Services.CreateAsyncScope();
                var service = new ContactService(
                    scope.ServiceProvider.GetRequiredService<IContactRepository>(),
                    scope.ServiceProvider.GetRequiredService<ICountryRepository>(),
                    TimeProvider.System);

                await service.CreateAsync(new CreateContactRequest($"Pessoa{i}", $"p{i}@email.com", "55", "11987654321"));
                return true;
            }
            catch (PhoneAlreadyRegisteredException)
            {
                return false;
            }
        }));

        Assert.Single(results, ok => ok);
        await WithRepositoryAsync(async repo => Assert.Single(await repo.ListActiveAsync()));
    }

    [Fact]
    public async Task GetActiveByPhones_ReturnsOnlyActiveContactsAcrossCountryCodes()
    {
        var maria = NewContact("Maria", "11987654321");
        var joao = NewContact("Joao", "21999998888");
        var portuguese = Contact.Create("Rui", "rui@email.com", Phone.Create("351", "912 345 678"));
        var deleted = NewContact("Ana", "31988887777");
        await AddAsync(maria);
        await AddAsync(joao);
        await AddAsync(portuguese);
        await AddAsync(deleted);
        await WithRepositoryAsync(async repo =>
        {
            (await repo.GetByIdAsync(deleted.Id))!.Delete(Now);
            await repo.SaveChangesAsync();
        });

        await WithRepositoryAsync(async repo =>
        {
            var found = await repo.GetActiveByPhonesAsync(
            [
                maria.Phone, portuguese.Phone, deleted.Phone,
                Phone.Create("55", "41977776666") // ninguem tem este
            ]);

            Assert.Equal(2, found.Count);
            Assert.Equal("Maria", found[maria.Phone.Normalized].Name);
            Assert.Equal("Rui", found[portuguese.Phone.Normalized].Name);
            Assert.False(found.ContainsKey(deleted.Phone.Normalized)); // excluido libera o numero
        });
    }

    [Fact]
    public async Task ResetTracking_AfterIndexViolation_AllowsSavingTheRemainingContactsOneByOne()
    {
        await AddAsync(NewContact("Existente", "11987654321"));

        await WithRepositoryAsync(async repo =>
        {
            var good1 = NewContact("Bia", "21999998888");
            var clash = NewContact("Clash", "11987654321"); // ja existe: o indice vai recusar
            var good2 = NewContact("Caio", "31988887777");

            await repo.AddAsync(good1);
            await repo.AddAsync(clash);
            await repo.AddAsync(good2);
            await Assert.ThrowsAsync<PhoneAlreadyRegisteredException>(() => repo.SaveChangesAsync());

            // O lote inteiro falhou; limpa o rastreio e regrava um a um.
            repo.ResetTracking();
            await repo.AddAsync(good1);
            await repo.SaveChangesAsync();
            await repo.AddAsync(good2);
            await repo.SaveChangesAsync();
        });

        await WithRepositoryAsync(async repo =>
        {
            var names = (await repo.ListActiveAsync()).Select(c => c.Name).ToList();
            Assert.Equal(new[] { "Bia", "Caio", "Existente" }, names);
        });
    }
}
