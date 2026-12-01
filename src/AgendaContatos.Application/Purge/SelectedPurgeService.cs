using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Application.Import;
using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Application.Purge;

public sealed record PurgeSelectedRequest(
    IReadOnlyList<Guid>? ContactIds,
    IReadOnlyList<Guid>? ReportIds,
    string? Password);

/// <summary>
/// Expurgo ANTECIPADO por escolha de um usuario autenticado: apaga de vez contatos da lixeira e relatorios de
/// importacao selecionados, sem esperar os 30 dias. Como e irreversivel, exige a senha de novo (o token sozinho
/// nao basta: token roubado nao apaga dados) e e tudo-ou-nada: qualquer problema e nada e apagado.
/// </summary>
public sealed class SelectedPurgeService(
    IContactRepository contacts,
    IImportReportRepository reports,
    IUserRepository users,
    IPasswordHasher hasher)
{
    /// <summary>Limite de itens (contatos + relatorios) por chamada: erro de clique nao esvazia a lixeira inteira.</summary>
    public const int MaxItems = 100;

    public async Task<PurgeResult> PurgeAsync(string login, PurgeSelectedRequest request, CancellationToken ct = default)
    {
        var contactIds = (request.ContactIds ?? []).Distinct().ToList();
        var reportIds = (request.ReportIds ?? []).Distinct().ToList();

        if (contactIds.Count + reportIds.Count == 0)
            throw new InvalidPurgeRequestException("Selecione ao menos um contato ou relatório.");

        if (contactIds.Count + reportIds.Count > MaxItems)
            throw new InvalidPurgeRequestException($"Selecione no máximo {MaxItems} itens por vez.");

        // Senha ANTES de qualquer regra que revele estado (ex.: "este contato esta ativo").
        await EnsurePasswordAsync(login, request.Password, ct);

        // So contato JA excluido pode ser apagado aqui; ativo na lista = pedido errado, nada e feito.
        var found = await contacts.GetByIdsAsync(contactIds, ct);
        if (found.Any(c => !c.IsDeleted))
            throw new InvalidContactOperationException(
                "A seleção tem contato ativo. Só contatos excluídos podem ser apagados definitivamente.");

        // O DELETE repete o filtro "excluido": se alguem restaurar entre a checagem e aqui, o contato fica.
        var deletedContacts = contactIds.Count == 0 ? 0 : await contacts.DeleteDeletedByIdsAsync(contactIds, ct);
        var deletedReports = reportIds.Count == 0 ? 0 : await reports.DeleteByIdsAsync(reportIds, ct);

        return new PurgeResult(deletedContacts, deletedReports);
    }

    private async Task EnsurePasswordAsync(string login, string? password, CancellationToken ct)
    {
        var normalized = (login ?? string.Empty).Trim().ToLowerInvariant();
        var user = normalized.Length == 0 ? null : await users.GetByLoginAsync(normalized, ct);
        var typed = password ?? string.Empty;

        // Confere sempre (mesmo sem usuario ou senha vazia/gigante) para o tempo nao denunciar nada.
        var ok = typed.Length is > 0 and <= PasswordPolicy.MaxLength && hasher.Verify(typed, user?.PasswordHash);

        if (user is null || !ok)
            throw new InvalidCredentialsException();
    }
}
