using AgendaContatos.Domain.Exceptions;
using AgendaContatos.Domain.Normalization;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Domain.Entities;

/// <summary>
/// Contato da agenda. O dominio nunca le o relogio: quem chama informa "now",
/// o que deixa as regras de 30 dias deterministicas e testaveis.
/// </summary>
public sealed class Contact
{
    /// <summary>Janela em que um contato excluido ainda pode ser restaurado (inclusive no ultimo dia).</summary>
    public static readonly TimeSpan RestoreWindow = TimeSpan.FromDays(30);

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public Phone Phone { get; private set; } = null!;

    /// <summary>Nulo = ativo. Preenchido = excluido logicamente e marca o inicio da janela.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    private Contact()
    {
    }

    public static Contact Create(string name, string email, Phone phone)
    {
        ArgumentNullException.ThrowIfNull(phone);

        // Mesma normalizacao para formulario, API e CSV: tudo passa por aqui.
        return new Contact
        {
            Id = Guid.NewGuid(),
            Name = NameNormalizer.Normalize(name),
            Email = EmailNormalizer.Normalize(email),
            Phone = phone
        };
    }

    /// <summary>
    /// Edita nome, e-mail e telefone com a mesma normalizacao do cadastro. So contato ativo: o excluido
    /// fica congelado ate ser restaurado ou expurgado. Valida tudo antes de alterar (nada muda se falhar).
    /// </summary>
    public void Update(string name, string email, Phone phone)
    {
        ArgumentNullException.ThrowIfNull(phone);

        if (IsDeleted)
            throw new InvalidContactOperationException("Contato excluído não pode ser editado; restaure-o primeiro.");

        var normalizedName = NameNormalizer.Normalize(name);
        var normalizedEmail = EmailNormalizer.Normalize(email);

        Name = normalizedName;
        Email = normalizedEmail;
        Phone = phone;
    }

    public void Delete(DateTimeOffset now)
    {
        if (IsDeleted)
            throw new InvalidContactOperationException("O contato já está excluído.");

        DeletedAt = now;
    }

    /// <param name="newPhone">
    /// Usado quando o telefone antigo foi ocupado por outro contato ativo enquanto este estava excluido.
    /// </param>
    public void Restore(DateTimeOffset now, Phone? newPhone = null)
    {
        if (!IsDeleted)
            throw new InvalidContactOperationException("O contato não está excluído.");

        if (!IsRestorable(now))
            throw new InvalidContactOperationException("O prazo de 30 dias para restauração expirou.");

        if (newPhone is not null)
            Phone = newPhone;

        DeletedAt = null;
    }

    public bool IsRestorable(DateTimeOffset now)
        => DeletedAt is { } deletedAt && now - deletedAt <= RestoreWindow;

    /// <summary>Excluido e fora da janela de restauracao: elegivel ao hard delete.</summary>
    public bool IsPurgeable(DateTimeOffset now)
        => DeletedAt is { } deletedAt && now - deletedAt > RestoreWindow;
}
