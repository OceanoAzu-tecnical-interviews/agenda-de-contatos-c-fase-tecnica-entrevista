using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Tests;

/// <summary>Edicao de contato, lixeira e lista de relatorios: so para usuario autenticado.</summary>
[Collection(ApiCollection.Name)]
public class ProtectedEndpointsApiTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _anonymous;
    private readonly HttpClient _admin;

    public ProtectedEndpointsApiTests(ApiFactory factory)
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

    private static object Body(string name = "Maria Silva", string email = "maria@email.com", string phone = "(11) 98765-4321")
        => new { name, email, countryCode = "55", phoneNumber = phone };

    private async Task<ContactDto> CreateAsync(object body)
    {
        var response = await _anonymous.PostAsJsonAsync("/api/contacts", body); // cadastro continua aberto
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContactDto>())!;
    }

    private async Task<Guid> ImportWithOneProblemAsync()
    {
        var csv = "nome,email,ddi,telefone\nJoao,sem-arroba,55,11987654321\n";
        using var form = new MultipartFormDataContent { { new StringContent(csv, Encoding.UTF8), "file", "c.csv" } };
        var response = await _anonymous.PostAsync("/api/contacts/import", form); // importacao continua aberta
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reportId").GetGuid();
    }

    // ---------- 401 sem token ----------

    [Fact]
    public async Task WithoutToken_EditTrashAndReportListAreRejected_WithNoSideEffect()
    {
        var maria = await CreateAsync(Body());

        var put = await _anonymous.PutAsJsonAsync($"/api/contacts/{maria.Id}", Body(name: "Invasor"));
        var trash = await _anonymous.GetAsync("/api/contacts/trash");
        var imports = await _anonymous.GetAsync("/api/imports");

        Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, trash.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, imports.StatusCode);
        var list = await _anonymous.GetFromJsonAsync<List<ContactDto>>("/api/contacts");
        Assert.Equal("Maria Silva", Assert.Single(list!).Name);
    }

    [Fact]
    public async Task OpenEndpoints_StayOpen()
    {
        Assert.Equal(HttpStatusCode.OK, (await _anonymous.GetAsync("/api/contacts")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _anonymous.GetAsync("/api/countries")).StatusCode);
    }

    // ---------- PUT /api/contacts/{id} ----------

    [Fact]
    public async Task Put_ValidData_Returns200AndPersists()
    {
        var maria = await CreateAsync(Body());

        var response = await _admin.PutAsJsonAsync($"/api/contacts/{maria.Id}",
            Body(name: "  Maria   Souza ", email: "MARIA.S@Email.com", phone: "(21) 99999-8888"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<ContactDto>())!;
        Assert.Equal(maria.Id, updated.Id);
        Assert.Equal("Maria Souza", updated.Name);
        Assert.Equal("maria.s@email.com", updated.Email);
        Assert.Equal("5521999998888", updated.PhoneNormalized);
        var list = await _anonymous.GetFromJsonAsync<List<ContactDto>>("/api/contacts");
        Assert.Equal("5521999998888", Assert.Single(list!).PhoneNormalized);
    }

    [Fact]
    public async Task Put_KeepingOwnPhone_Returns200()
    {
        var maria = await CreateAsync(Body());

        var response = await _admin.PutAsJsonAsync($"/api/contacts/{maria.Id}", Body(name: "Maria Souza"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Put_PhoneOfAnotherActiveContact_Returns409()
    {
        var maria = await CreateAsync(Body());
        await CreateAsync(Body("Joao", "joao@email.com", "(21) 99999-8888"));

        var response = await _admin.PutAsJsonAsync($"/api/contacts/{maria.Id}", Body(phone: "21999998888"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Put_InvalidEmail_Returns400WithTheField()
    {
        var maria = await CreateAsync(Body());

        var response = await _admin.PutAsJsonAsync($"/api/contacts/{maria.Id}", Body(email: "sem-arroba"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("email", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("field").GetString());
    }

    [Fact]
    public async Task Put_DeletedContact_Returns422_AndUnknownId_Returns404()
    {
        var maria = await CreateAsync(Body());
        await _anonymous.DeleteAsync($"/api/contacts/{maria.Id}");

        var deleted = await _admin.PutAsJsonAsync($"/api/contacts/{maria.Id}", Body(name: "Outra"));
        var unknown = await _admin.PutAsJsonAsync($"/api/contacts/{Guid.NewGuid()}", Body());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    // ---------- GET /api/contacts/trash ----------

    [Fact]
    public async Task Trash_ListsOnlyDeletedContacts()
    {
        var maria = await CreateAsync(Body());
        await CreateAsync(Body("Joao", "joao@email.com", "(21) 99999-8888"));
        await _anonymous.DeleteAsync($"/api/contacts/{maria.Id}");

        var response = await _admin.GetAsync("/api/contacts/trash");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var trash = (await response.Content.ReadFromJsonAsync<List<ContactDto>>())!;
        var only = Assert.Single(trash);
        Assert.Equal(maria.Id, only.Id);
        Assert.Equal(_factory.Clock.GetUtcNow(), only.DeletedAt);
    }

    // ---------- GET /api/imports ----------

    [Fact]
    public async Task Imports_ListsSummariesWithoutThePersonalDataOfTheRows()
    {
        var reportId = await ImportWithOneProblemAsync();

        var response = await _admin.GetAsync("/api/imports");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        var item = JsonDocument.Parse(text).RootElement.EnumerateArray().Single();
        Assert.Equal(reportId, item.GetProperty("id").GetGuid());
        Assert.Equal("c.csv", item.GetProperty("fileName").GetString());
        Assert.Equal(1, item.GetProperty("openIssues").GetInt32());
        Assert.DoesNotContain("sem-arroba", text); // so o detalhe (GET /api/imports/{id}) traz os valores
    }
}
