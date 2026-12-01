using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure.Tests;

[Collection(SqlServerCollection.Name)]
public class UserPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly SqlServerFixture _fixture;

    public UserPersistenceTests(SqlServerFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => _fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static User Make(string login, string email, string hash, UserRole role = UserRole.Client, UserStatus status = UserStatus.Pending)
        => User.Create(login, "Fulano de Tal", email, hash, role, status, Now);

    private async Task SaveAsync(User user)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        await repo.AddAsync(user);
        await repo.SaveChangesAsync();
    }

    [Fact]
    public async Task SavedUser_IsFoundByLogin_WithItsHash()
    {
        var user = Make("Admin", "admin@agenda.local", "hash-qualquer");
        await SaveAsync(user);

        await using var scope = _fixture.Services.CreateAsyncScope();
        var found = await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetByLoginAsync("admin");

        Assert.NotNull(found);
        Assert.Equal(user.Id, found.Id);
        Assert.Equal("hash-qualquer", found.PasswordHash);
        Assert.Equal(Now, found.CreatedAt);
    }

    [Fact]
    public async Task UnknownLogin_ReturnsNull()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();

        Assert.Null(await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetByLoginAsync("ninguem"));
    }

    [Fact]
    public async Task DuplicateLogin_IsRefusedByTheDatabase_AsUserAlreadyExists()
    {
        await SaveAsync(Make("admin", "um@email.com", "h1"));

        await Assert.ThrowsAsync<UserAlreadyExistsException>(() => SaveAsync(Make("admin", "dois@email.com", "h2")));
    }

    [Fact]
    public async Task ProfileIsPersisted_NameEmailRoleAndStatus()
    {
        await SaveAsync(Make("ana", "Ana@Email.com", "h", UserRole.Client, UserStatus.Pending));

        await using var scope = _fixture.Services.CreateAsyncScope();
        var found = await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetByLoginAsync("ana");

        Assert.NotNull(found);
        Assert.Equal("Fulano de Tal", found.Name);
        Assert.Equal("ana@email.com", found.Email);
        Assert.Equal(UserRole.Client, found.Role);
        Assert.Equal(UserStatus.Pending, found.Status);
    }

    [Fact]
    public async Task DuplicateEmail_IsRefusedByTheDatabase_WithTheEmailField()
    {
        await SaveAsync(Make("ana", "ana@email.com", "h1"));

        var ex = await Assert.ThrowsAsync<UserAlreadyExistsException>(() => SaveAsync(Make("outra", "ANA@email.com", "h2")));

        Assert.Equal("email", ex.Field);
    }

    [Fact]
    public async Task DuplicateLogin_ReportsTheLoginField()
    {
        await SaveAsync(Make("ana", "ana@email.com", "h1"));

        var ex = await Assert.ThrowsAsync<UserAlreadyExistsException>(() => SaveAsync(Make("ana", "outro@email.com", "h2")));

        Assert.Equal("login", ex.Field);
    }

    [Fact]
    public async Task ExistsByEmail_FindsOnlyExistingEmails()
    {
        await SaveAsync(Make("ana", "ana@email.com", "h1"));

        await using var scope = _fixture.Services.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        Assert.True(await repo.ExistsByEmailAsync("ana@email.com"));
        Assert.False(await repo.ExistsByEmailAsync("nao@email.com"));
    }
}
