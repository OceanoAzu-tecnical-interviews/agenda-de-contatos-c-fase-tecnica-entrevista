namespace AgendaContatos.Domain.Exceptions;

/// <summary>Dados do contato violam uma regra (nome, e-mail).</summary>
public sealed class InvalidContactException : Exception
{
    public InvalidContactException(string message) : base(message)
    {
    }
}
