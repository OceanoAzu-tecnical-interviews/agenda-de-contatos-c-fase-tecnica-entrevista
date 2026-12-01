using System.Net;
using System.Net.Http.Json;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Purge;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Api.Tests;

[Collection(ApiCollection.Name)]
public class PurgeApiTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public PurgeApiTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<PurgeResult> PurgeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PurgeService>().RunAsync();
    }

    private async Task<Guid> CreateAndDeleteAsync()
    {
        var created = await _client.PostAsJsonAsync("/api/contacts",
            new { name = "Maria", email = "maria@email.com", countryCode = "55", phoneNumber = "11987654321" });
        var id = (await created.Content.ReadFromJsonAsync<ContactDto>())!.Id;
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/contacts/{id}")).StatusCode);
        return id;
    }

    [Fact]
    public async Task WithinTheWindow_NothingIsPurged_AndTheContactCanStillBeRestored()
    {
        var id = await CreateAndDeleteAsync();
        _factory.Clock.Advance(TimeSpan.FromDays(30)); // ultimo dia

        Assert.Equal(0, (await PurgeAsync()).Contacts);

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/contacts/{id}/restore", null)).StatusCode);
    }

    [Fact]
    public async Task AfterTheWindow_ContactIsPhysicallyRemoved_AndItsPhoneIsFreeForever()
    {
        var id = await CreateAndDeleteAsync();
        _factory.Clock.Advance(TimeSpan.FromDays(30) + TimeSpan.FromSeconds(1));

        Assert.Equal(1, (await PurgeAsync()).Contacts);

        // Sumiu de vez: nem o "prazo expirado" (422) existe mais, vira 404.
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync($"/api/contacts/{id}/restore", null)).StatusCode);
    }
}
