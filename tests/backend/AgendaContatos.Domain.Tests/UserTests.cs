using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Tests;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    private static User Make(
        string login = "admin", string hash = "hash", string name = "Administrador", string email = "admin@agenda.local",
        UserRole role = UserRole.Admin, UserStatus status = UserStatus.Active)
        => User.Create(login, name, email, hash, role, status, Now);

    [Fact]
    public void Create_NormalizesLoginToTrimmedLowercase()
    {
        var user = Make(login: "  Admin.Master ");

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
        => Assert.Equal(login, Make(login: login).Login);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]                      // curto demais
    [InlineData("com espaco")]
    [InlineData("acentuação")]
    [InlineData("drop;table")]
    public void Create_RejectsInvalidLogin(string login)
    {
        var ex = Assert.Throws<InvalidUserException>(() => Make(login: login));

        Assert.Equal("login", ex.Field);
    }

    [Fact]
    public void Create_RejectsLoginLongerThan50()
        => Assert.Throws<InvalidUserException>(() => Make(login: new string('a', 51)));

    [Fact]
    public void Create_AcceptsLoginWithExactly50()
        => Assert.Equal(50, Make(login: new string('a', 50)).Login.Length);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_RequiresAPasswordHash(string hash)
    {
        var ex = Assert.Throws<InvalidUserException>(() => Make(hash: hash));

        Assert.Equal("password", ex.Field);
    }

    // ---------- Perfil: nome, e-mail, papel e status ----------

    [Fact]
    public void Create_NormalizesNameAndEmailLikeContacts()
    {
        var user = Make(name: "  Maria   Silva ", email: "  MARIA@Email.COM ");

        Assert.Equal("Maria Silva", user.Name);
        Assert.Equal("maria@email.com", user.Email);
    }

    [Theory]
    [InlineData("", "a@b.co", "name")]
    [InlineData("   ", "a@b.co", "name")]
    [InlineData("Maria", "sem-arroba", "email")]
    [InlineData("Maria", "", "email")]
    [InlineData("Maria", "ação@email.com", "email")]
    public void Create_RejectsInvalidNameOrEmail_WithTheFailingField(string name, string email, string field)
    {
        var ex = Assert.Throws<InvalidUserException>(() => Make(name: name, email: email));

        Assert.Equal(field, ex.Field);
    }

    [Fact]
    public void Create_RejectsNameLongerThanTheLimit()
    {
        var ex = Assert.Throws<InvalidUserException>(() => Make(name: new string('a', 201)));

        Assert.Equal("name", ex.Field);
    }

    [Theory]
    [InlineData(UserRole.Admin, UserStatus.Active)]
    [InlineData(UserRole.Client, UserStatus.Pending)]
    [InlineData(UserRole.Client, UserStatus.Active)]
    public void Create_KeepsRoleAndStatus(UserRole role, UserStatus status)
    {
        var user = Make(role: role, status: status);

        Assert.Equal(role, user.Role);
        Assert.Equal(status, user.Status);
        Assert.Equal(status == UserStatus.Active, user.IsActive);
    }
}
