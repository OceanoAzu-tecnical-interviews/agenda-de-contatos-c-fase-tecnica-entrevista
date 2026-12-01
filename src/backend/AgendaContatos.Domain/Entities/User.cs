using System.Text.RegularExpressions;
using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.Normalization;

namespace AgendaContatos.Domain.Entities;

/// <summary>
/// Quem pode usar as operacoes protegidas. Guarda apenas o HASH da senha (quem calcula o hash e a Application/Infrastructure;
/// o dominio nunca ve a senha). Tem nome e e-mail (mesmas regras dos contatos), um papel (<see cref="UserRole"/>) e um
/// status: quem se cadastra sozinho nasce Cliente e Pendente; admin e cliente de demonstracao vem da subida do sistema.
/// </summary>
public sealed partial class User
{
    public const int LoginMinLength = 3;
    public const int LoginMaxLength = 50;

    public Guid Id { get; private set; }
    public string Login { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public UserStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsActive => Status == UserStatus.Active;

    private User()
    {
    }

    public static User Create(
        string login, string name, string email, string passwordHash, UserRole role, UserStatus status, DateTimeOffset now)
    {
        var normalized = (login ?? string.Empty).Trim().ToLowerInvariant();

        if (normalized.Length is < LoginMinLength or > LoginMaxLength || !ValidLogin().IsMatch(normalized))
            throw new InvalidUserException("login",
                $"O login deve ter de {LoginMinLength} a {LoginMaxLength} caracteres: letras minúsculas sem acento, números, '.', '_', '-' ou '@'.");

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new InvalidUserException("password", "A senha é obrigatória.");

        // Nome e e-mail seguem a mesma regra dos contatos (uma so implementacao); o erro sai como erro de usuario.
        var (normalizedName, normalizedEmail) = NormalizeProfile(name, email);

        return new User
        {
            Id = Guid.NewGuid(),
            Login = normalized,
            Name = normalizedName,
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            Role = role,
            Status = status,
            CreatedAt = now
        };
    }

    private static (string Name, string Email) NormalizeProfile(string name, string email)
    {
        try
        {
            return (NameNormalizer.Normalize(name), EmailNormalizer.Normalize(email));
        }
        catch (InvalidContactException ex)
        {
            throw new InvalidUserException(ex.Field, ex.Message);
        }
    }

    [GeneratedRegex("^[a-z0-9._@-]+$")]
    private static partial Regex ValidLogin();
}
