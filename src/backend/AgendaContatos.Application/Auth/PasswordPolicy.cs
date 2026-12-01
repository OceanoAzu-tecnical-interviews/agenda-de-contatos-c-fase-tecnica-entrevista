using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Application.Auth;

/// <summary>Regras minimas de senha. O teto existe para a senha enviada nao virar trabalho de CPU ilimitado (PBKDF2 e caro de proposito).</summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static void EnsureValid(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length is < MinLength or > MaxLength)
            throw new InvalidUserException("password", $"A senha deve ter de {MinLength} a {MaxLength} caracteres.");
    }
}
