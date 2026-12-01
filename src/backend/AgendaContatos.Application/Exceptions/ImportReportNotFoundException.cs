namespace AgendaContatos.Application.Exceptions;

/// <summary>Relatorio (ou linha dele) inexistente ou ja expirado: para quem consulta, e a mesma coisa. A Api traduz para 404.</summary>
public sealed class ImportReportNotFoundException : Exception
{
    public ImportReportNotFoundException(string message) : base(message)
    {
    }

    public static ImportReportNotFoundException Report(Guid id)
        => new($"Relatório de importação '{id}' não encontrado ou expirado.");

    public static ImportReportNotFoundException Issue(Guid id)
        => new($"Linha '{id}' não encontrada neste relatório.");
}
