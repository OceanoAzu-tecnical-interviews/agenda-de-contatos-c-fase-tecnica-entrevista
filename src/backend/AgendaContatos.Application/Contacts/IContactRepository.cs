using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Contacts;

/// <summary>Contrato de persistencia. A implementacao (EF Core) fica na Infrastructure.</summary>
public interface IContactRepository
{
    Task AddAsync(Contact contact, CancellationToken ct = default);

    Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Existe contato ATIVO (nao excluido) com este telefone normalizado?</summary>
    Task<bool> ExistsActiveWithPhoneAsync(string normalizedPhone, CancellationToken ct = default);

    /// <summary>Existe OUTRO contato ativo (id diferente) com este telefone? Usada na edicao.</summary>
    Task<bool> ExistsOtherActiveWithPhoneAsync(string normalizedPhone, Guid exceptId, CancellationToken ct = default);

    /// <summary>Contatos excluidos (lixeira), do excluido mais recentemente para o mais antigo.</summary>
    Task<IReadOnlyList<Contact>> ListDeletedAsync(CancellationToken ct = default);

    /// <summary>
    /// Busca de uma vez os contatos ATIVOS que ocupam qualquer um dos telefones informados (usada na importacao,
    /// em vez de uma consulta por linha). A chave do resultado e <see cref="Phone.Normalized"/>.
    /// </summary>
    Task<IReadOnlyDictionary<string, Contact>> GetActiveByPhonesAsync(
        IReadOnlyCollection<Phone> phones, CancellationToken ct = default);

    /// <summary>
    /// Descarta o que foi adicionado e ainda nao gravado. Necessario depois de um SaveChanges que falhou,
    /// para poder regravar os contatos um a um.
    /// </summary>
    void ResetTracking();

    Task<IReadOnlyList<Contact>> ListActiveAsync(CancellationToken ct = default);

    /// <summary>Carrega (sem rastrear) os contatos com estes ids, ativos ou excluidos. Ids inexistentes simplesmente nao voltam.</summary>
    Task<IReadOnlyList<Contact>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// Expurgo antecipado: apaga fisicamente, direto no banco, os contatos destes ids QUE ESTEJAM EXCLUIDOS
    /// (contato ativo nunca e apagado por aqui). Devolve quantos apagou.
    /// </summary>
    Task<int> DeleteDeletedByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// Expurgo: apaga fisicamente os contatos excluidos ha mais que a janela de restauracao (<c>Contact.IsPurgeable</c>).
    /// Executa direto no banco, sem carregar os dados pessoais na memoria. Devolve quantos apagou.
    /// </summary>
    Task<int> DeletePurgeableAsync(DateTimeOffset now, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
