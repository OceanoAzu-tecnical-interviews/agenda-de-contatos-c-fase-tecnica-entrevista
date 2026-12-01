using AgendaContatos.Application.Auth;
using AgendaContatos.Infrastructure.Auth;

namespace AgendaContatos.Infrastructure.Tests;

public class Pbkdf2PasswordHasherTests
{
    private readonly IPasswordHasher _hasher = new Pbkdf2PasswordHasher();

    [Fact]
    public void Hash_NeverContainsThePlainPassword_AndDeclaresTheAlgorithm()
    {
        var hash = _hasher.Hash("Senha_Forte_1");

        Assert.DoesNotContain("Senha_Forte_1", hash);
        Assert.StartsWith("pbkdf2-sha256$", hash);
    }

    [Fact]
    public void Hash_SamePasswordTwice_GivesDifferentHashes_BecauseOfTheRandomSalt()
        => Assert.NotEqual(_hasher.Hash("Senha_Forte_1"), _hasher.Hash("Senha_Forte_1"));

    [Fact]
    public void Verify_CorrectPassword_IsTrue_WrongOrDifferentCase_IsFalse()
    {
        var hash = _hasher.Hash("Senha_Forte_1");

        Assert.True(_hasher.Verify("Senha_Forte_1", hash));
        Assert.False(_hasher.Verify("senha_forte_1", hash));
        Assert.False(_hasher.Verify("Senha_Forte_2", hash));
        Assert.False(_hasher.Verify("", hash));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("texto-qualquer")]
    [InlineData("pbkdf2-sha256$abc")]
    [InlineData("pbkdf2-sha256$x$y$z")]
    [InlineData("md5$1$AAAA$BBBB")]
    public void Verify_MissingOrMalformedHash_IsFalse_AndNeverThrows(string? hash)
        => Assert.False(_hasher.Verify("Senha_Forte_1", hash));

    [Fact]
    public void Verify_AcceptsAHashMadeWithOtherIterations_SoTheCostCanBeRaisedLater()
    {
        var old = new Pbkdf2PasswordHasher(iterations: 1_000).Hash("Senha_Forte_1");

        Assert.True(_hasher.Verify("Senha_Forte_1", old)); // o custo vem gravado dentro do hash
    }

    [Fact]
    public void Constructor_RefusesAbsurdlyLowIterations()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new Pbkdf2PasswordHasher(iterations: 10));
}
