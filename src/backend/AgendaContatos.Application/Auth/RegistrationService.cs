using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Auth;

public sealed record RegisterRequest(string Name, string Email, string Login, string Password);

/// <summary>O que volta de um cadastro. Nunca a senha nem o hash.</summary>
public sealed record RegisteredUserDto(Guid Id, string Name, string Email, string Login, string Status)
{
    public static RegisteredUserDto From(User user) => new(user.Id, user.Name, user.Email, user.Login, user.Status.ToString());
}

/// <summary>
/// Cadastro aberto: qualquer pessoa cria uma conta, mas ela nasce CLIENTE e PENDENTE (papel e status nunca vem do pedido).
/// So loga depois que um admin ativar. Revela se login/e-mail ja existem (inevitavel num cadastro); sem limite de tentativas.
/// </summary>
public sealed class RegistrationService(IUserRepository users, IPasswordHasher hasher, TimeProvider clock)
{
    public async Task<RegisteredUserDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        PasswordPolicy.EnsureValid(request.Password);

        var user = User.Create(
            request.Login, request.Name, request.Email, hasher.Hash(request.Password),
            UserRole.Client, UserStatus.Pending, clock.GetUtcNow());

        if (await users.GetByLoginAsync(user.Login, ct) is not null)
            throw new UserAlreadyExistsException("login", user.Login);

        if (await users.ExistsByEmailAsync(user.Email, ct))
            throw new UserAlreadyExistsException("email", user.Email);

        await users.AddAsync(user, ct);
        await users.SaveChangesAsync(ct); // corrida: o indice unico barra e vira o mesmo UserAlreadyExistsException

        return RegisteredUserDto.From(user);
    }
}
