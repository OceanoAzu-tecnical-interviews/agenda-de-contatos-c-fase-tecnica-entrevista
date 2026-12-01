using System.Security.Cryptography;
using AgendaContatos.Application.Auth;

namespace AgendaContatos.Infrastructure.Auth;

/// <summary>
/// PBKDF2-HMAC-SHA256 do proprio .NET (sem biblioteca externa). Formato: <c>pbkdf2-sha256$iteracoes$sal$hash</c>.
/// O custo vem gravado dentro do hash, entao da para aumentar as iteracoes no futuro sem invalidar senhas antigas.
/// 600.000 iteracoes e a recomendacao atual da OWASP para essa combinacao.
/// </summary>
public sealed class Pbkdf2PasswordHasher(int iterations = Pbkdf2PasswordHasher.DefaultIterations) : IPasswordHasher
{
    public const int DefaultIterations = 600_000;

    private const string Prefix = "pbkdf2-sha256";
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int MinIterations = 1_000;
    private const int MaxIterations = 5_000_000; // um hash adulterado no banco nao pode travar o servidor

    private readonly int _iterations = iterations >= MinIterations
        ? iterations
        : throw new ArgumentOutOfRangeException(nameof(iterations), $"Mínimo de {MinIterations} iterações.");

    // Sal fixo so para o "trabalho de fachada" quando nao ha hash valido para conferir.
    private static readonly byte[] DummySalt = new byte[SaltBytes];

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Derive(password, salt, _iterations);

        return $"{Prefix}${_iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string? hash)
    {
        if (!TryParse(hash, out var iterationsInHash, out var salt, out var expected))
        {
            Derive(password, DummySalt, _iterations); // mesmo custo de uma conferencia real
            return false;
        }

        var actual = Derive(password, salt, iterationsInHash);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations)
        => Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);

    private static bool TryParse(string? hash, out int iterations, out byte[] salt, out byte[] expected)
    {
        iterations = 0;
        salt = [];
        expected = [];

        var parts = hash?.Split('$');
        if (parts is not [Prefix, var iterationsText, var saltText, var hashText]
            || !int.TryParse(iterationsText, out iterations)
            || iterations is < MinIterations or > MaxIterations)
            return false;

        try
        {
            salt = Convert.FromBase64String(saltText);
            expected = Convert.FromBase64String(hashText);
        }
        catch (FormatException)
        {
            return false;
        }

        return salt.Length > 0 && expected.Length == HashBytes;
    }
}
