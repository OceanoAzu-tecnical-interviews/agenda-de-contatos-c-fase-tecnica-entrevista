using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Tests;

[Collection(ApiCollection.Name)]
public class PurgeSelectedApiTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _anonymous;
    private readonly HttpClient _admin;

    public PurgeSelectedApiTests(ApiFactory factory)
    {
        _factory = factory;
        _anonymous = factory.CreateClient();
        _admin = factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        await _factory.ResetAsync();
        var login = await _anonymous.PostAsJsonAsync("/api/auth/login",
            new { login = ApiFactory.AdminLogin, password = ApiFactory.AdminPassword });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        _admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Guid> CreateAsync(string name, string phone, bool delete)
    {
        var response = await _anonymous.PostAsJsonAsync("/api/contacts",
            new { name, email = $"{name.ToLowerInvariant()}@email.com", countryCode = "55", phoneNumber = phone });
        var id = (await response.Content.ReadFromJsonAsync<ContactDto>())!.Id;
        if (delete)
            await _anonymous.DeleteAsync($"/api/contacts/{id}");
        return id;
    }

    private async Task<Guid> ImportReportAsync()
    {
        var csv = "nome,email,ddi,telefone\nJoao,sem-arroba,55,11911112222\n";
        using var form = new MultipartFormDataContent { { new StringContent(csv, Encoding.UTF8), "file", "c.csv" } };
        var response = await _anonymous.PostAsync("/api/contacts/import", form);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reportId").GetGuid();
    }

    private static object Body(IEnumerable<Guid>? contactIds = null, IEnumerable<Guid>? reportIds = null,
        string password = ApiFactory.AdminPassword)
        => new { contactIds = contactIds ?? [], reportIds = reportIds ?? [], password };

    private Task<HttpResponseMessage> PurgeAsync(HttpClient client, object body)
        => client.PostAsJsonAsync("/api/purge/selected", body);

    private async Task<int> TrashCountAsync()
        => (await _admin.GetFromJsonAsync<List<ContactDto>>("/api/contacts/trash"))!.Count;

    [Fact]
    public async Task WithoutToken_Returns401_AndDeletesNothing()
    {
        var id = await CreateAsync("Maria", "11987654321", delete: true);

        var response = await PurgeAsync(_anonymous, Body([id]));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, await TrashCountAsync());
    }

    [Fact]
    public async Task WrongPassword_Returns401_AndDeletesNothing()
    {
        var id = await CreateAsync("Maria", "11987654321", delete: true);
        var report = await ImportReportAsync();

        var response = await PurgeAsync(_admin, Body([id], [report], password: "senha-errada"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, await TrashCountAsync());
        Assert.Single((await _admin.GetFromJsonAsync<JsonElement>("/api/imports")).EnumerateArray());
    }

    [Fact]
    public async Task CorrectPassword_DeletesTheSelectedItemsForGood_EvenInsideTheRestoreWindow()
    {
        var id = await CreateAsync("Maria", "11987654321", delete: true);
        var kept = await CreateAsync("Ana", "21999998888", delete: true);
        var report = await ImportReportAsync();

        var response = await PurgeAsync(_admin, Body([id], [report]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("contacts").GetInt32());
        Assert.Equal(1, body.GetProperty("importReports").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await _anonymous.PostAsync($"/api/contacts/{id}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _anonymous.GetAsync($"/api/imports/{report}")).StatusCode);
        Assert.Equal(kept, Assert.Single((await _admin.GetFromJsonAsync<List<ContactDto>>("/api/contacts/trash"))!).Id);
    }

    [Fact]
    public async Task ActiveContactInTheList_Returns422_AndDeletesNothing()
    {
        var deleted = await CreateAsync("Maria", "11987654321", delete: true);
        var active = await CreateAsync("Ana", "21999998888", delete: false);

        var response = await PurgeAsync(_admin, Body([deleted, active]));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(1, await TrashCountAsync());
        Assert.Single((await _anonymous.GetFromJsonAsync<List<ContactDto>>("/api/contacts"))!);
    }

    [Fact]
    public async Task OverTheLimitOrEmpty_Returns400()
    {
        var tooMany = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, (await PurgeAsync(_admin, Body(tooMany))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PurgeAsync(_admin, Body())).StatusCode);
    }
}
