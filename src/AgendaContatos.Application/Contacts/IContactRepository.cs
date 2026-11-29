using AgendaContatos.Domain.Entities;

namespace AgendaContatos.Application.Contacts;

/// <summary>Contrato de persistencia. A implementacao (EF Core) fica na Infrastructure.</summary>
public interface IContactRepository
{
    Task AddAsync(Contact contact, CancellationToken ct = default);

    Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Existe contato ATIVO (nao excluido) com este telefone normalizado?</summary>
    Task<bool> ExistsActiveWithPhoneAsync(string normalizedPhone, CancellationToken ct = default);

    Task<IReadOnlyList<Contact>> ListActiveAsync(CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
