using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Auth;

public sealed record LoginRequest(string Login, string Password);

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public interface IUserRepository
{
    /// <summary>Busca pelo login JA normalizado (minusculo, sem espacos nas pontas).</summary>
    Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);

    /// <summary>Busca pelo e-mail JA normalizado (minusculo, sem espacos nas pontas).</summary>
    Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default);

    Task AddAsync(User user, CancellationToken ct = default);

    /// <exception cref="Exceptions.UserAlreadyExistsException">Login ou e-mail repetido (inclusive em corrida entre instancias).</exception>
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Hash de senha com sal e custo ajustavel. A implementacao fica na Infrastructure.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Confere a senha. Com hash ausente ou malformado devolve false GASTANDO o mesmo trabalho de uma conferencia
    /// real, para o tempo de resposta nao revelar se o usuario existe. Nunca lanca excecao.
    /// </summary>
    bool Verify(string password, string? hash);
}

/// <summary>Emite o token de acesso. A implementacao (JWT) fica na Api.</summary>
public interface ITokenIssuer
{
    AccessToken Issue(User user, DateTimeOffset now);
}
