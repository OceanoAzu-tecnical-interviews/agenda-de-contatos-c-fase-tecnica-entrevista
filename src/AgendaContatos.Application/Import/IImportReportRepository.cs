using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Import;

/// <summary>
/// Persistencia do relatorio de importacao. Compartilha o mesmo DbContext do repositorio de contatos:
/// um unico SaveChangesAsync grava contato novo e linha resolvida na MESMA transacao.
/// </summary>
public interface IImportReportRepository
{
    Task AddAsync(ImportReport report, CancellationToken ct = default);

    /// <summary>Carrega o relatorio com as linhas. Nao verifica expiracao: quem chama decide.</summary>
    Task<ImportReport?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Todos os relatorios (com as linhas, para contar as abertas), inclusive vencidos: quem chama filtra.</summary>
    Task<IReadOnlyList<ImportReport>> ListAsync(CancellationToken ct = default);

    /// <summary>Marca para exclusao (as linhas saem junto, em cascata).</summary>
    void Remove(ImportReport report);

    /// <summary>Exclusao fisica (com as linhas, em cascata) dos relatorios destes ids, vencidos ou nao. Devolve quantos apagou.</summary>
    Task<int> DeleteByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>Exclusao fisica dos relatorios vencidos (para o job de expurgo). Devolve quantos apagou.</summary>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
