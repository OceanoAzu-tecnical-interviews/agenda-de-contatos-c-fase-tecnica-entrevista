using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Tests.Fakes;

public sealed class FakeUserRepository : IUserRepository
{
    private readonly List<User> _pending = [];

    public List<User> Items { get; } = [];

    /// <summary>Simula a corrida: outra instancia criou o mesmo login entre a consulta e o save.</summary>
    public bool RaceOnSave { get; set; }

    public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
        => Task.FromResult(Items.FirstOrDefault(u => u.Login == login));

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default)
        => Task.FromResult(Items.Any(u => u.Email == email));

    public Task AddAsync(User user, CancellationToken ct = default)
    {
        _pending.Add(user);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        if (RaceOnSave)
        {
            var login = _pending.FirstOrDefault()?.Login ?? "admin";
            _pending.Clear();
            throw new UserAlreadyExistsException("login", login);
        }

        Items.AddRange(_pending);
        _pending.Clear();
        return Task.CompletedTask;
    }
}

/// <summary>Hash falso e instantaneo: o PBKDF2 de verdade e testado na Infrastructure.</summary>
public sealed class FakePasswordHasher : IPasswordHasher
{
    public int VerifyCalls { get; private set; }

    public string Hash(string password) => $"hashed:{password}";

    public bool Verify(string password, string? hash)
    {
        VerifyCalls++;
        return hash == $"hashed:{password}";
    }
}

public sealed class FakeTokenIssuer : ITokenIssuer
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    public User? LastUser { get; private set; }

    public AccessToken Issue(User user, DateTimeOffset now)
    {
        LastUser = user;
        return new($"token-for-{user.Login}", now + Lifetime);
    }
}
