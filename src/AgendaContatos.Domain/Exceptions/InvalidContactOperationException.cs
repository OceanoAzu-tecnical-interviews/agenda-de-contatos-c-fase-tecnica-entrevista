namespace AgendaContatos.Domain.Exceptions;

/// <summary>Operacao nao permitida no estado atual do contato (ex.: restaurar fora da janela).</summary>
public sealed class InvalidContactOperationException : Exception
{
    public InvalidContactOperationException(string message) : base(message)
    {
    }
}
