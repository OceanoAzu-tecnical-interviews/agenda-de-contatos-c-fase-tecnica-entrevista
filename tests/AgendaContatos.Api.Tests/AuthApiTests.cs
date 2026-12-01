using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AgendaContatos.Api.Tests;

[Collection(ApiCollection.Name)]
public class AuthApiTests
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public AuthApiTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private Task<HttpResponseMessage> LoginAsync(string login = ApiFactory.AdminLogin, string password = ApiFactory.AdminPassword)
        => _client.PostAsJsonAsync("/api/auth/login", new { login, password });

    private async Task<string> TokenAsync()
    {
        var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    }

    private Task<HttpResponseMessage> MeAsync(string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Login_Valid_Returns200WithTokenAndExpiryOneHourAhead()
    {
        var response = await LoginAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("token").GetString()));
        Assert.Equal(_factory.Clock.GetUtcNow().AddHours(1), body.GetProperty("expiresAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownUser_Return401WithTheSameMessage()
    {
        var wrongPassword = await LoginAsync(password: "errada");
        var unknownUser = await LoginAsync(login: "ninguem");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
        var a = await wrongPassword.Content.ReadFromJsonAsync<JsonElement>();
        var b = await unknownUser.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(a.GetProperty("detail").GetString(), b.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_EmptyBody_Returns401()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(null)).StatusCode);

    [Fact]
    public async Task Me_WithGarbageToken_Returns401()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync("isso.nao.e-um-jwt")).StatusCode);

    [Fact]
    public async Task Me_WithValidToken_ReturnsTheLogin()
    {
        var response = await MeAsync(await TokenAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ApiFactory.AdminLogin, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("login").GetString());
    }

    [Fact]
    public async Task Me_AfterTheTokenExpires_Returns401()
    {
        var token = await TokenAsync();
        _factory.Clock.Advance(TimeSpan.FromMinutes(61));

        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Me_JustBeforeExpiry_StillWorks()
    {
        var token = await TokenAsync();
        _factory.Clock.Advance(TimeSpan.FromMinutes(59));

        Assert.Equal(HttpStatusCode.OK, (await MeAsync(token)).StatusCode);
    }

    [Fact]
    public async Task Me_WithATokenSignedByAnotherKey_Returns401()
    {
        var forged = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(
            new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
                issuer: "agenda-contatos", audience: "agenda-contatos",
                claims: [new System.Security.Claims.Claim("login", ApiFactory.AdminLogin)],
                expires: _factory.Clock.GetUtcNow().AddHours(1).UtcDateTime,
                signingCredentials: new Microsoft.IdentityModel.Tokens.SigningCredentials(
                    new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                        System.Text.Encoding.UTF8.GetBytes("outra-chave-qualquer-com-mais-de-32-caracteres!")),
                    Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(forged)).StatusCode);
    }
}
