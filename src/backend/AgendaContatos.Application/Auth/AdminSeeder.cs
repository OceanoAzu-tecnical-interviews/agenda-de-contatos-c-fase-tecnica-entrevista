using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Auth;

/// <summary>
/// Cria o administrador inicial na subida (nao existe cadastro aberto). Se o login ja existe nao muda NADA,
/// nem a senha: trocar a variavel de ambiente depois nao troca a senha de quem ja existe.
/// </summary>
public sealed class AdminSeeder(IUserRepository users, IPasswordHasher hasher, TimeProvider clock)
{
    /// <returns>true se criou; false se ja existia (inclusive quando outra instancia criou primeiro).</returns>
    public async Task<bool> EnsureAdminAsync(string login, string password, CancellationToken ct = default)
    {
        PasswordPolicy.EnsureValid(password);

        // Valida o login antes de consultar: o User.Create tambem normaliza.
        var admin = User.Create(login, hasher.Hash(password), clock.GetUtcNow());

        if (await users.GetByLoginAsync(admin.Login, ct) is not null)
            return false;

        await users.AddAsync(admin, ct);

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
