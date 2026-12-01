namespace AgendaContatos.Domain.Exceptions;

/// <summary>Operacao nao permitida no estado atual do relatorio de importacao (expirado, linha ja resolvida...).</summary>
public sealed class InvalidImportOperationException : Exception
{
    public InvalidImportOperationException(string message) : base(message)
    {
    }
}
