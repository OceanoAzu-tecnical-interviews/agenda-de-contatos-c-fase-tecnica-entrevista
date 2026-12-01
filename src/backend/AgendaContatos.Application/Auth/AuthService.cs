using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Auth;

public sealed class AuthService(IUserRepository users, IPasswordHasher hasher, ITokenIssuer tokens, TimeProvider clock)
{
    public async Task<AccessToken> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var login = (request.Login ?? string.Empty).Trim().ToLowerInvariant();
        var password = request.Password ?? string.Empty;

        // Entradas impossiveis nem chegam ao banco nem ao hash (senha gigante nao vira trabalho de CPU).
        if (login.Length is 0 or > User.LoginMaxLength || password.Length is 0 or > PasswordPolicy.MaxLength)
            throw new InvalidCredentialsException();

        var user = await users.GetByLoginAsync(login, ct);

        // Confere SEMPRE, mesmo sem usuario, para o tempo de resposta nao revelar quais logins existem.
        var passwordOk = hasher.Verify(password, user?.PasswordHash);

        if (user is null || !passwordOk)
            throw new InvalidCredentialsException();

        // So depois de acertar a senha: quem nao sabe a senha nao descobre se a conta existe nem se esta pendente.
        if (!user.IsActive)
            throw new AccountPendingException();

        return tokens.Issue(user, clock.GetUtcNow());
    }
}
