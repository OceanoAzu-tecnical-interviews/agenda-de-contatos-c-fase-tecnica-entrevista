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
        var user = User.Create("Admin", "hash-qualquer", Now);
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
        await SaveAsync(User.Create("admin", "h1", Now));

        await Assert.ThrowsAsync<UserAlreadyExistsException>(() => SaveAsync(User.Create("admin", "h2", Now)));
    }
}
