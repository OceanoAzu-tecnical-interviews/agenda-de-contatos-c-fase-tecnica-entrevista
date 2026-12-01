using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Application.Tests;

public class AuthServiceTests
{
    private readonly FakeUserRepository _users = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly AuthService _auth;
    private readonly AdminSeeder _seeder;

    public AuthServiceTests()
    {
        _auth = new AuthService(_users, _hasher, new FakeTokenIssuer(), _clock);
        _seeder = new AdminSeeder(_users, _hasher, _clock);
    }

    private async Task SeedAdminAsync() => await _seeder.EnsureAdminAsync("admin", "Senha_Forte_1");

    // ---------- Login ----------

    [Fact]
    public async Task Login_WithCorrectCredentials_ReturnsTokenAndExpiry()
    {
        await SeedAdminAsync();

        var result = await _auth.LoginAsync(new LoginRequest("admin", "Senha_Forte_1"));

        Assert.Equal("token-for-admin", result.Token);
        Assert.Equal(_clock.GetUtcNow() + FakeTokenIssuer.Lifetime, result.ExpiresAt);
    }

    [Fact]
    public async Task Login_IgnoresCaseAndSurroundingSpacesInTheLogin_ButNotInThePassword()
    {
        await SeedAdminAsync();

        await _auth.LoginAsync(new LoginRequest("  ADMIN ", "Senha_Forte_1"));

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginRequest("admin", "senha_forte_1")));
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownUser_FailTheSameWay()
    {
        await SeedAdminAsync();

        var wrongPassword = await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginRequest("admin", "errada")));
        var unknownUser = await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginRequest("ninguem", "Senha_Forte_1")));

        Assert.Equal(wrongPassword.Message, unknownUser.Message); // nao revela qual dos dois falhou
    }

    [Fact]
    public async Task Login_UnknownUser_StillRunsAPasswordCheck_SoResponseTimeDoesNotRevealTheUser()
    {
        var before = _hasher.VerifyCalls;

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginRequest("ninguem", "qualquer")));

        Assert.Equal(before + 1, _hasher.VerifyCalls);
    }

    [Theory]
    [InlineData(null, "x")]
    [InlineData("", "x")]
    [InlineData("admin", null)]
    [InlineData("admin", "")]
    public async Task Login_EmptyFields_AreInvalidCredentials(string? login, string? password)
    {
        await SeedAdminAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => _auth.LoginAsync(new LoginRequest(login!, password!)));
    }

    [Fact]
    public async Task Login_HugePassword_IsRejectedWithoutHashing()
    {
        await SeedAdminAsync();
        var before = _hasher.VerifyCalls;

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginRequest("admin", new string('x', PasswordPolicy.MaxLength + 1))));

        Assert.Equal(before, _hasher.VerifyCalls); // senha gigante nao vira trabalho de CPU
    }

    // ---------- AdminSeeder ----------

    [Fact]
    public async Task SeedAdmin_CreatesUserWithHashedPassword_AndNormalizedLogin()
    {
        var created = await _seeder.EnsureAdminAsync("  Admin ", "Senha_Forte_1");

        Assert.True(created);
        var user = Assert.Single(_users.Items);
        Assert.Equal("admin", user.Login);
        Assert.NotEqual("Senha_Forte_1", user.PasswordHash);
        Assert.Equal(_clock.GetUtcNow(), user.CreatedAt);
    }

    [Fact]
    public async Task SeedAdmin_WhenLoginAlreadyExists_DoesNothing_AndKeepsTheOldPassword()
    {
        await SeedAdminAsync();

        var created = await _seeder.EnsureAdminAsync("admin", "Outra_Senha_9");

        Assert.False(created);
        Assert.Single(_users.Items);
        await _auth.LoginAsync(new LoginRequest("admin", "Senha_Forte_1")); // a senha antiga continua valendo
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("1234567")]
    public async Task SeedAdmin_WeakPassword_Throws_AndCreatesNothing(string password)
    {
        var ex = await Assert.ThrowsAsync<InvalidUserException>(() => _seeder.EnsureAdminAsync("admin", password));

        Assert.Equal("password", ex.Field);
        Assert.Empty(_users.Items);
    }

    [Fact]
    public async Task SeedAdmin_PasswordLongerThanTheLimit_Throws()
        => await Assert.ThrowsAsync<InvalidUserException>(
            () => _seeder.EnsureAdminAsync("admin", new string('x', PasswordPolicy.MaxLength + 1)));

    [Fact]
    public async Task SeedAdmin_InvalidLogin_Throws()
        => await Assert.ThrowsAsync<InvalidUserException>(() => _seeder.EnsureAdminAsync("a b", "Senha_Forte_1"));

    [Fact]
    public async Task SeedAdmin_WhenAnotherInstanceCreatedItFirst_IsNotAnError()
    {
        _users.RaceOnSave = true; // duas instancias subindo juntas

        var created = await _seeder.EnsureAdminAsync("admin", "Senha_Forte_1");

        Assert.False(created);
    }
}
