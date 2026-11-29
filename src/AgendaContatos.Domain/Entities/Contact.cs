using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Domain.Entities;

// Esqueleto: a implementacao vem no proximo commit (TDD).
public sealed class Contact
{
    public static readonly TimeSpan RestoreWindow = TimeSpan.FromDays(30);

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public Phone Phone { get; private set; } = null!;
    public DateTimeOffset? DeletedAt { get; private set; }
    public bool IsDeleted => DeletedAt is not null;

    private Contact()
    {
    }

    public static Contact Create(string name, string email, Phone phone)
        => throw new NotImplementedException();

    public void Delete(DateTimeOffset now) => throw new NotImplementedException();

    public void Restore(DateTimeOffset now, Phone? newPhone = null) => throw new NotImplementedException();

    public bool IsRestorable(DateTimeOffset now) => throw new NotImplementedException();

    public bool IsPurgeable(DateTimeOffset now) => throw new NotImplementedException();
}
