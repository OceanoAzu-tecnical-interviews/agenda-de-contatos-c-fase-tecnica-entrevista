using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Application.Tests;

public class RegistrationServiceTests
{
    private readonly FakeUserRepository _users = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly RegistrationService _service;

    public RegistrationServiceTests() => _service = new RegistrationService(_users, _hasher, _clock);

    private static RegisterRequest Ana(string login = "ana", string email = "ana@email.com", string password = "Senha_Forte_1")
        => new("Ana Lima", email, login, password);

    [Fact]
    public async Task Register_CreatesAPendingClient_WithHashedPasswordAndNormalizedData()
    {
        var result = await _service.RegisterAsync(new RegisterRequest("  Ana   Lima ", " ANA@Email.com ", "  Ana.Lima ", "Senha_Forte_1"));

        var user = Assert.Single(_users.Items);
        Assert.Equal("Ana Lima", user.Name);
        Assert.Equal("ana@email.com", user.Email);
        Assert.Equal("ana.lima", user.Login);
        Assert.Equal(UserRole.Client, user.Role);
        Assert.Equal(UserStatus.Pending, user.Status);
        Assert.Equal(_clock.GetUtcNow(), user.CreatedAt);
        Assert.NotEqual("Senha_Forte_1", user.PasswordHash);
        Assert.Equal(user.Id, result.Id);
        Assert.Equal("Pending", result.Status);
    }

    [Fact]
    public async Task Register_ResultNeverCarriesThePasswordOrItsHash()
    {
        var result = await _service.RegisterAsync(Ana());

        var text = System.Text.Json.JsonSerializer.Serialize(result);
        Assert.DoesNotContain("Senha_Forte_1", text);
        Assert.DoesNotContain("hashed", text);
    }

    [Fact]
    public async Task Register_DuplicateLogin_IsRefused_WithTheLoginField()
    {
        await _service.RegisterAsync(Ana());

        var ex = await Assert.ThrowsAsync<UserAlreadyExistsException>(
            () => _service.RegisterAsync(Ana(login: "  ANA ", email: "outra@email.com")));

        Assert.Equal("login", ex.Field);
        Assert.Single(_users.Items);
    }

    [Fact]
    public async Task Register_DuplicateEmail_IsRefused_CaseInsensitive_WithTheEmailField()
    {
        await _service.RegisterAsync(Ana());

        var ex = await Assert.ThrowsAsync<UserAlreadyExistsException>(
            () => _service.RegisterAsync(Ana(login: "outra", email: "ANA@EMAIL.COM")));

        Assert.Equal("email", ex.Field);
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("1234567")]
    public async Task Register_WeakPassword_IsRefused_WithTheField_AndNothingIsSaved(string password)
    {
        var ex = await Assert.ThrowsAsync<InvalidUserException>(() => _service.RegisterAsync(Ana(password: password)));

        Assert.Equal("password", ex.Field);
        Assert.Empty(_users.Items);
    }

    [Theory]
    [InlineData("", "ana@email.com", "ana", "name")]
    [InlineData("Ana", "sem-arroba", "ana", "email")]
    [InlineData("Ana", "ana@email.com", "a b", "login")]
    [InlineData("Ana", "ana@email.com", "ab", "login")]
    public async Task Register_InvalidField_IsRefused_WithTheFailingField(string name, string email, string login, string field)
    {
        var ex = await Assert.ThrowsAsync<InvalidUserException>(
            () => _service.RegisterAsync(new RegisterRequest(name, email, login, "Senha_Forte_1")));

        Assert.Equal(field, ex.Field);
        Assert.Empty(_users.Items);
    }

    [Fact]
    public async Task Register_NullFields_AreInvalidNotACrash()
    {
        await Assert.ThrowsAsync<InvalidUserException>(() => _service.RegisterAsync(new RegisterRequest(null!, null!, null!, null!)));
    }

    [Fact]
    public async Task Register_WhenTheDatabaseRefusesBecauseOfARace_IsTheSameDuplicateError()
    {
        _users.RaceOnSave = true; // outra requisicao gravou o mesmo login/e-mail entre a consulta e o save

        await Assert.ThrowsAsync<UserAlreadyExistsException>(() => _service.RegisterAsync(Ana()));
    }
}
