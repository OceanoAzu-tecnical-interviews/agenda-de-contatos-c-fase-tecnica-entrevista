namespace AgendaContatos.Domain.Exceptions;

/// <summary>Dados do contato violam uma regra. <see cref="Field"/> diz qual campo o formulario deve marcar.</summary>
public sealed class InvalidContactException : Exception
{
    public InvalidContactException(string field, string message) : base(message)
    {
        Field = field;
    }

    public string Field { get; }
}
