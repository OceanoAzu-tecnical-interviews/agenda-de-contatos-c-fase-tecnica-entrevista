using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Tests;

[Collection(ApiCollection.Name)]
public class ContactsApiTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public ContactsApiTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static object Maria(string phone = "(11) 98765-4321")
        => new { name = "Maria Silva", email = "maria@email.com", countryCode = "55", phoneNumber = phone };

    private static object Joao(string phone = "(21) 99999-8888")
        => new { name = "Joao Souza", email = "joao@email.com", countryCode = "55", phoneNumber = phone };

    private async Task<ContactDto> CreateAsync(object body)
    {
        var response = await _client.PostAsJsonAsync("/api/contacts", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<JsonElement>());

    [Fact]
    public async Task GetCountries_ReturnsSeededList()
    {
        var response = await _client.GetAsync("/api/countries");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var countries = await response.Content.ReadFromJsonAsync<List<CountryDto>>();
        Assert.Contains(countries!, c => c.Iso2 == "BR" && c.CountryCode == "55");
    }

    [Fact]
    public async Task Post_ValidContact_Returns201WithNormalizedPhone()
    {
        var response = await _client.PostAsJsonAsync("/api/contacts", Maria());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var dto = await response.Content.ReadFromJsonAsync<ContactDto>();
        Assert.Equal("5511987654321", dto!.PhoneNormalized);
    }

    [Fact]
    public async Task Post_DuplicatePhone_Returns409WithFriendlyMessage()
    {
        await CreateAsync(Maria("(11) 98765-4321"));

        var response = await _client.PostAsJsonAsync("/api/contacts", Joao("11987654321"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal("phone", problem.GetProperty("field").GetString());
        Assert.Contains("já cadastrado", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Post_MobileWithoutNinthDigit_Returns400OnPhoneField()
    {
        var response = await _client.PostAsJsonAsync("/api/contacts", Maria("11 88765-4321"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("phone", (await ProblemAsync(response)).GetProperty("field").GetString());
    }

    [Fact]
    public async Task Post_UnknownCountryCode_Returns400OnPhoneField()
    {
        var body = new { name = "Maria", email = "maria@email.com", countryCode = "999", phoneNumber = "11987654321" };

        var response = await _client.PostAsJsonAsync("/api/contacts", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("phone", (await ProblemAsync(response)).GetProperty("field").GetString());
    }

    [Fact]
    public async Task Post_InvalidEmail_Returns400OnEmailField()
    {
        var body = new { name = "Maria", email = "sem-arroba", countryCode = "55", phoneNumber = "11987654321" };

        var response = await _client.PostAsJsonAsync("/api/contacts", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("email", (await ProblemAsync(response)).GetProperty("field").GetString());
    }

    [Fact]
    public async Task Delete_RemovesFromListAndUnknownIdReturns404()
    {
        var maria = await CreateAsync(Maria());

        var deleted = await _client.DeleteAsync($"/api/contacts/{maria.Id}");
        var list = await _client.GetFromJsonAsync<List<ContactDto>>("/api/contacts");
        var missing = await _client.DeleteAsync($"/api/contacts/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty(list!);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Restore_WithinWindow_Returns200()
    {
        var maria = await CreateAsync(Maria());
        await _client.DeleteAsync($"/api/contacts/{maria.Id}");
        _factory.Clock.Advance(TimeSpan.FromDays(5));

        var response = await _client.PostAsync($"/api/contacts/{maria.Id}/restore", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single((await _client.GetFromJsonAsync<List<ContactDto>>("/api/contacts"))!);
    }

    [Fact]
    public async Task Restore_PhoneTakenMeanwhile_Returns409_ThenSucceedsWithNewPhone()
    {
        var maria = await CreateAsync(Maria());
        await _client.DeleteAsync($"/api/contacts/{maria.Id}");
        await CreateAsync(Joao("11987654321"));

        var conflict = await _client.PostAsync($"/api/contacts/{maria.Id}/restore", content: null);
        var retry = await _client.PostAsJsonAsync(
            $"/api/contacts/{maria.Id}/restore", new { countryCode = "55", phoneNumber = "(31) 98888-7777" });

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal("5531988887777", (await retry.Content.ReadFromJsonAsync<ContactDto>())!.PhoneNormalized);
    }

    [Fact]
    public async Task Restore_AfterWindow_Returns422()
    {
        var maria = await CreateAsync(Maria());
        await _client.DeleteAsync($"/api/contacts/{maria.Id}");
        _factory.Clock.Advance(TimeSpan.FromDays(31));

        var response = await _client.PostAsync($"/api/contacts/{maria.Id}/restore", content: null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("30 dias", (await ProblemAsync(response)).GetProperty("detail").GetString());
    }
}
