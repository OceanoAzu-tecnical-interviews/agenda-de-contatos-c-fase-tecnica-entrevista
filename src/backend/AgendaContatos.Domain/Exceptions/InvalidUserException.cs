namespace AgendaContatos.Domain.Exceptions;

/// <summary>Login ou senha fora das regras. <see cref="Field"/> diz qual campo falhou.</summary>
public sealed class InvalidUserException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
