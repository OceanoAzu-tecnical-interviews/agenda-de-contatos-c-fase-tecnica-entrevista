using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Tests;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_NormalizesLoginToTrimmedLowercase()
    {
        var user = User.Create("  Admin.Master ", "hash", Now);

        Assert.Equal("admin.master", user.Login);
        Assert.Equal("hash", user.PasswordHash);
        Assert.Equal(Now, user.CreatedAt);
        Assert.NotEqual(Guid.Empty, user.Id);
    }

    [Theory]
    [InlineData("a@b.co")]
    [InlineData("maria_silva-01")]
    [InlineData("abc")]
    public void Create_AcceptsSimpleLogins(string login)
        => Assert.Equal(login, User.Create(login, "hash", Now).Login);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]                      // curto demais
    [InlineData("com espaco")]
    [InlineData("acentuação")]
    [InlineData("drop;table")]
    public void Create_RejectsInvalidLogin(string login)
    {
        var ex = Assert.Throws<InvalidUserException>(() => User.Create(login, "hash", Now));

        Assert.Equal("login", ex.Field);
    }

    [Fact]
    public void Create_RejectsLoginLongerThan50()
        => Assert.Throws<InvalidUserException>(() => User.Create(new string('a', 51), "hash", Now));

    [Fact]
    public void Create_AcceptsLoginWithExactly50()
        => Assert.Equal(50, User.Create(new string('a', 50), "hash", Now).Login.Length);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_RequiresAPasswordHash(string hash)
    {
        var ex = Assert.Throws<InvalidUserException>(() => User.Create("admin", hash, Now));

        Assert.Equal("password", ex.Field);
    }
}
