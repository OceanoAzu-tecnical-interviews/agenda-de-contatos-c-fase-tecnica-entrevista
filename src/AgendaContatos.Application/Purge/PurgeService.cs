using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;

namespace AgendaContatos.Application.Purge;

/// <param name="Contacts">Contatos apagados de vez.</param>
/// <param name="ImportReports">Relatorios de importacao vencidos apagados de vez.</param>
public sealed record PurgeResult(int Contacts, int ImportReports);

/// <summary>
/// Expurgo (LGPD: nao guardar dado pessoal alem da finalidade). Apaga FISICAMENTE:
/// contatos excluidos ha mais de 30 dias (fora da janela de restauracao) e relatorios de importacao vencidos.
/// As duas regras ja sao as mesmas que o resto do sistema usa para "nao existe mais" (fronteira inclusiva
/// no 30o dia), entao nada e apagado enquanto ainda puder ser restaurado ou consultado.
/// Idempotente: rodar duas vezes, ou em duas instancias ao mesmo tempo, nao tem efeito colateral.
/// </summary>
public sealed class PurgeService(
    IContactRepository contacts,
    IImportReportRepository reports,
    TimeProvider clock)
{
    public async Task<PurgeResult> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        var deletedContacts = await contacts.DeletePurgeableAsync(now, ct);
        var deletedReports = await reports.DeleteExpiredAsync(now, ct);

        return new PurgeResult(deletedContacts, deletedReports);
    }
}
