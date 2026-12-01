using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Tests;

/// <summary>Cadastro aberto (conta pendente), papeis Admin e Cliente e o que cada um pode.</summary>
[Collection(ApiCollection.Name)]
public class RegistrationAndRolesApiTests : IAsyncLifetime
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _anonymous;

    public RegistrationAndRolesApiTests(ApiFactory factory)
    {
        _factory = factory;
        _anonymous = factory.CreateClient();
    }

    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static object Ana(string login = "ana", string email = "ana@email.com", string password = "Senha_Forte_1")
        => new { name = "Ana Lima", email, login, password };

    private Task<HttpResponseMessage> RegisterAsync(object body) => _anonymous.PostAsJsonAsync("/api/auth/register", body);

    private Task<HttpResponseMessage> LoginAsync(string login, string password)
        => _anonymous.PostAsJsonAsync("/api/auth/login", new { login, password });

    private async Task<HttpClient> ClientFor(string login, string password)
    {
        var response = await LoginAsync(login, password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private Task<HttpClient> AdminAsync() => ClientFor(ApiFactory.AdminLogin, ApiFactory.AdminPassword);
    private Task<HttpClient> ClientUserAsync() => ClientFor(ApiFactory.ClientLogin, ApiFactory.ClientPassword);

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    // ---------- Cadastro ----------

    [Fact]
    public async Task Register_WithoutToken_Returns201_AndNeverEchoesThePassword()
    {
        var response = await RegisterAsync(Ana());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Senha_Forte_1", text);
        Assert.DoesNotContain("pbkdf2", text, StringComparison.OrdinalIgnoreCase);
        var body = JsonDocument.Parse(text).RootElement;
        Assert.Equal("Ana Lima", body.GetProperty("name").GetString());
        Assert.Equal("ana@email.com", body.GetProperty("email").GetString());
        Assert.Equal("ana", body.GetProperty("login").GetString());
        Assert.Equal("Pending", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Register_NormalizesNameEmailAndLogin()
    {
        var response = await RegisterAsync(new { name = "  Ana   Lima ", email = " ANA@Email.com ", login = "  ANA.Lima ", password = "Senha_Forte_1" });

        var body = await BodyAsync(response);
        Assert.Equal("Ana Lima", body.GetProperty("name").GetString());
        Assert.Equal("ana@email.com", body.GetProperty("email").GetString());
        Assert.Equal("ana.lima", body.GetProperty("login").GetString());
    }

    [Fact]
    public async Task Register_CannotChooseItsOwnRoleOrStatus()
    {
        var response = await RegisterAsync(new { name = "Ana", email = "ana@email.com", login = "ana", password = "Senha_Forte_1", role = "Admin", status = "Active" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Pending", (await BodyAsync(response)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync("ana", "Senha_Forte_1")).StatusCode); // segue pendente
    }

    [Theory]
    [InlineData("", "ana@email.com", "ana", "Senha_Forte_1", "name")]
    [InlineData("Ana", "sem-arroba", "ana", "Senha_Forte_1", "email")]
    [InlineData("Ana", "ana@email.com", "a b", "Senha_Forte_1", "login")]
    [InlineData("Ana", "ana@email.com", "ana", "curta", "password")]
    public async Task Register_InvalidData_Returns400_WithTheField(string name, string email, string login, string password, string field)
    {
        var response = await RegisterAsync(new { name, email, login, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(field, (await BodyAsync(response)).GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_DuplicateLoginOrEmail_Returns409_WithTheField()
    {
        await RegisterAsync(Ana());

        var login = await RegisterAsync(Ana(email: "outra@email.com"));
        var email = await RegisterAsync(Ana(login: "outra", email: "ANA@email.com"));
        var seeded = await RegisterAsync(Ana(login: "admin", email: "novo@email.com")); // login da semente

        Assert.Equal(HttpStatusCode.Conflict, login.StatusCode);
        Assert.Equal("login", (await BodyAsync(login)).GetProperty("field").GetString());
        Assert.Equal(HttpStatusCode.Conflict, email.StatusCode);
        Assert.Equal("email", (await BodyAsync(email)).GetProperty("field").GetString());
        Assert.Equal(HttpStatusCode.Conflict, seeded.StatusCode);
    }

    [Fact]
    public async Task Register_EmptyBody_Returns400_NotAServerError()
    {
        var response = await _anonymous.PostAsJsonAsync("/api/auth/register", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Login de conta pendente ----------

    [Fact]
    public async Task Login_PendingAccount_WithCorrectPassword_Returns403_AndNoToken()
    {
        await RegisterAsync(Ana());

        var response = await LoginAsync("ana", "Senha_Forte_1");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await BodyAsync(response);
        Assert.False(body.TryGetProperty("token", out _));
        Assert.Contains("aprovação", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_PendingAccount_WithWrongPassword_Returns401_NotRevealingThePendingState()
    {
        await RegisterAsync(Ana());

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("ana", "errada")).StatusCode);
    }

    // ---------- Papeis ----------

    [Fact]
    public async Task SeededUsers_AdminAndClient_CanLogin_AndTheTokenCarriesTheRole()
    {
        foreach (var (login, password, role) in new[]
                 {
                     (ApiFactory.AdminLogin, ApiFactory.AdminPassword, "Admin"),
                     (ApiFactory.ClientLogin, ApiFactory.ClientPassword, "Client")
                 })
        {
            var response = await LoginAsync(login, password);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var token = new JwtSecurityTokenHandler().ReadJwtToken((await BodyAsync(response)).GetProperty("token").GetString());
            Assert.Equal(role, token.Claims.Single(c => c.Type == "role").Value);
        }
    }

    [Fact]
    public async Task Me_ReturnsLoginAndRole()
    {
        var me = await BodyAsync(await (await ClientUserAsync()).GetAsync("/api/auth/me"));

        Assert.Equal("cliente", me.GetProperty("login").GetString());
        Assert.Equal("Client", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Client_CanUseTheContactsAreas_EditAndTrash()
    {
        var client = await ClientUserAsync();
        var created = await _anonymous.PostAsJsonAsync("/api/contacts",
            new { name = "Maria", email = "maria@email.com", countryCode = "55", phoneNumber = "11987654321" });
        var id = (await created.Content.ReadFromJsonAsync<ContactDto>())!.Id;

        var edit = await client.PutAsJsonAsync($"/api/contacts/{id}",
            new { name = "Maria Souza", email = "maria@email.com", countryCode = "55", phoneNumber = "11987654321" });
        var trash = await client.GetAsync("/api/contacts/trash");
        var imports = await client.GetAsync("/api/imports");

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(HttpStatusCode.OK, trash.StatusCode);
        Assert.Equal(HttpStatusCode.OK, imports.StatusCode);
    }

    [Fact]
    public async Task Client_CannotDoTheEarlyPurge_Returns403_AndDeletesNothing()
    {
        var created = await _anonymous.PostAsJsonAsync("/api/contacts",
            new { name = "Maria", email = "maria@email.com", countryCode = "55", phoneNumber = "11987654321" });
        var id = (await created.Content.ReadFromJsonAsync<ContactDto>())!.Id;
        await _anonymous.DeleteAsync($"/api/contacts/{id}");

        var response = await (await ClientUserAsync()).PostAsJsonAsync("/api/purge/selected",
            new { contactIds = new[] { id }, reportIds = Array.Empty<Guid>(), password = ApiFactory.ClientPassword });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var trash = await (await AdminAsync()).GetFromJsonAsync<List<ContactDto>>("/api/contacts/trash");
        Assert.Single(trash!);
    }

    [Fact]
    public async Task Admin_CanDoTheEarlyPurge()
    {
        var created = await _anonymous.PostAsJsonAsync("/api/contacts",
            new { name = "Maria", email = "maria@email.com", countryCode = "55", phoneNumber = "11987654321" });
        var id = (await created.Content.ReadFromJsonAsync<ContactDto>())!.Id;
        await _anonymous.DeleteAsync($"/api/contacts/{id}");

        var response = await (await AdminAsync()).PostAsJsonAsync("/api/purge/selected",
            new { contactIds = new[] { id }, reportIds = Array.Empty<Guid>(), password = ApiFactory.AdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ATokenWithoutRoleClaim_IsNotAnAdmin()
    {
        // Token assinado com a chave certa mas sem "role": nao pode virar Admin por omissao.
        var settingsKey = "chave-somente-para-testes-com-32-ou-mais-caracteres";
        var forged = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "agenda-contatos", "agenda-contatos",
            [new System.Security.Claims.Claim("login", "admin")],
            expires: _factory.Clock.GetUtcNow().AddHours(1).UtcDateTime,
            signingCredentials: new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(settingsKey)),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)));
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);

        var response = await client.PostAsJsonAsync("/api/purge/selected",
            new { contactIds = new[] { Guid.NewGuid() }, reportIds = Array.Empty<Guid>(), password = ApiFactory.AdminPassword });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
