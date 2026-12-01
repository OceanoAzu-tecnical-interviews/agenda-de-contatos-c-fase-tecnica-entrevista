using System.Text.RegularExpressions;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Entities;

/// <summary>
/// Quem pode usar as operacoes protegidas. Guarda apenas o HASH da senha (quem calcula o hash e a Application/Infrastructure;
/// o dominio nunca ve a senha). Nao ha cadastro aberto: usuarios sao criados pela subida do sistema.
/// </summary>
public sealed partial class User
{
    public const int LoginMinLength = 3;
    public const int LoginMaxLength = 50;

    public Guid Id { get; private set; }
    public string Login { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private User()
    {
    }

    public static User Create(string login, string passwordHash, DateTimeOffset now)
    {
        var normalized = (login ?? string.Empty).Trim().ToLowerInvariant();

        if (normalized.Length is < LoginMinLength or > LoginMaxLength || !ValidLogin().IsMatch(normalized))
            throw new InvalidUserException("login",
                $"O login deve ter de {LoginMinLength} a {LoginMaxLength} caracteres: letras minúsculas sem acento, números, '.', '_', '-' ou '@'.");

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new InvalidUserException("password", "A senha é obrigatória.");

        return new User { Id = Guid.NewGuid(), Login = normalized, PasswordHash = passwordHash, CreatedAt = now };
    }

    [GeneratedRegex("^[a-z0-9._@-]+$")]
    private static partial Regex ValidLogin();
}
