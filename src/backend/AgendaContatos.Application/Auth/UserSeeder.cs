using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Auth;

/// <summary>Usuario criado na subida do sistema (admin e cliente de demonstracao). Nasce ATIVO.</summary>
public sealed record SeedUser(string Login, string Password, string Name, string Email, UserRole Role);

/// <summary>
/// Cria os usuarios iniciais na subida. Se o login ja existe nao muda NADA, nem a senha: trocar a variavel de
/// ambiente depois nao troca a senha de quem ja existe.
/// </summary>
public sealed class UserSeeder(IUserRepository users, IPasswordHasher hasher, TimeProvider clock)
{
    /// <returns>true se criou; false se ja existia (inclusive quando outra instancia criou primeiro).</returns>
    public async Task<bool> EnsureAsync(SeedUser seed, CancellationToken ct = default)
    {
        PasswordPolicy.EnsureValid(seed.Password);

        // Valida tudo antes de consultar: o User.Create tambem normaliza login, nome e e-mail.
        var user = User.Create(seed.Login, seed.Name, seed.Email, hasher.Hash(seed.Password), seed.Role, UserStatus.Active, clock.GetUtcNow());

        if (await users.GetByLoginAsync(user.Login, ct) is not null)
            return false;

        await users.AddAsync(user, ct);

        try
        {
            await users.SaveChangesAsync(ct);
            return true;
        }
        catch (UserAlreadyExistsException)
        {
            return false; // duas instancias subindo juntas: a outra venceu, o resultado e o mesmo
        }
    }
}
