namespace AgendaContatos.Application.Exceptions;

public sealed class ContactNotFoundException : Exception
{
    public ContactNotFoundException(Guid id) : base($"Contato '{id}' não encontrado.")
    {
    }
}
