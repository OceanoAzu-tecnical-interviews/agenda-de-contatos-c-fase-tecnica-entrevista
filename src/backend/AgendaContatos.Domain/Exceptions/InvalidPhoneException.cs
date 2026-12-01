namespace AgendaContatos.Domain.Exceptions;

public sealed class InvalidPhoneException : Exception
{
    public InvalidPhoneException(string message) : base(message)
    {
    }
}
