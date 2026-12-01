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
    private readonly UserSeeder _seeder;

    public AuthServiceTests()
    {
        _auth = new AuthService(_users, _hasher, new FakeTokenIssuer(), _clock);
        _seeder = new UserSeeder(_users, _hasher, _clock);
    }

    private static SeedUser Admin(string login = "admin", string password = "Senha_Forte_1")
        => new(login, password, "Administrador", "admin@agenda.local", UserRole.Admin);

    private async Task SeedAdminAsync() => await _seeder.EnsureAsync(Admin());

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

    // ---------- UserSeeder ----------

    [Fact]
    public async Task SeedAdmin_CreatesUserWithHashedPassword_AndNormalizedLogin()
    {
        var created = await _seeder.EnsureAsync(Admin("  Admin ", "Senha_Forte_1"));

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

        var created = await _seeder.EnsureAsync(Admin("admin", "Outra_Senha_9"));

        Assert.False(created);
        Assert.Single(_users.Items);
        await _auth.LoginAsync(new LoginRequest("admin", "Senha_Forte_1")); // a senha antiga continua valendo
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("1234567")]
    public async Task SeedAdmin_WeakPassword_Throws_AndCreatesNothing(string password)
    {
        var ex = await Assert.ThrowsAsync<InvalidUserException>(() => _seeder.EnsureAsync(Admin("admin", password)));

        Assert.Equal("password", ex.Field);
        Assert.Empty(_users.Items);
    }

    [Fact]
    public async Task SeedAdmin_PasswordLongerThanTheLimit_Throws()
        => await Assert.ThrowsAsync<InvalidUserException>(
            () => _seeder.EnsureAsync(Admin("admin", new string('x', PasswordPolicy.MaxLength + 1))));

    [Fact]
    public async Task SeedAdmin_InvalidLogin_Throws()
        => await Assert.ThrowsAsync<InvalidUserException>(() => _seeder.EnsureAsync(Admin("a b", "Senha_Forte_1")));

    [Fact]
    public async Task SeedAdmin_WhenAnotherInstanceCreatedItFirst_IsNotAnError()
    {
        _users.RaceOnSave = true; // duas instancias subindo juntas

        var created = await _seeder.EnsureAsync(Admin("admin", "Senha_Forte_1"));

        Assert.False(created);
    }

    // ---------- Conta pendente / papel ----------

    private async Task AddPendingClientAsync()
    {
        var user = User.Create("ana", "Ana Lima", "ana@email.com", _hasher.Hash("Senha_Forte_1"), UserRole.Client, UserStatus.Pending, _clock.GetUtcNow());
        _users.Items.Add(user);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Login_PendingAccountWithCorrectPassword_ThrowsAccountPending_AndIssuesNoToken()
    {
        await AddPendingClientAsync();

        await Assert.ThrowsAsync<AccountPendingException>(() => _auth.LoginAsync(new LoginRequest("ana", "Senha_Forte_1")));
    }

    [Fact]
    public async Task Login_PendingAccountWithWrongPassword_IsJustInvalidCredentials_SoItDoesNotRevealThePendingState()
    {
        await AddPendingClientAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => _auth.LoginAsync(new LoginRequest("ana", "errada")));
    }

    [Fact]
    public async Task Login_IssuesTheTokenForTheUserWithItsRole()
    {
        var tokens = new FakeTokenIssuer();
        var auth = new AuthService(_users, _hasher, tokens, _clock);
        await _seeder.EnsureAsync(new SeedUser("cliente", "Senha_Forte_1", "Cliente Demo", "cliente@agenda.local", UserRole.Client));

        await auth.LoginAsync(new LoginRequest("cliente", "Senha_Forte_1"));

        Assert.Equal(UserRole.Client, tokens.LastUser!.Role);
    }

    // ---------- Semente com papeis ----------

    [Fact]
    public async Task Seed_CreatesActiveUsersWithTheGivenRoleNameAndEmail()
    {
        await _seeder.EnsureAsync(Admin());
        await _seeder.EnsureAsync(new SeedUser("cliente", "Senha_Forte_2", "Cliente Demo", "CLIENTE@agenda.local", UserRole.Client));

        var client = _users.Items.Single(u => u.Login == "cliente");
        Assert.Equal(UserRole.Client, client.Role);
        Assert.Equal(UserStatus.Active, client.Status);
        Assert.Equal("Cliente Demo", client.Name);
        Assert.Equal("cliente@agenda.local", client.Email);
        Assert.Equal(UserRole.Admin, _users.Items.Single(u => u.Login == "admin").Role);
    }
}
