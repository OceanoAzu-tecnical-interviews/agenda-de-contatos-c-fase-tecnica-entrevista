using AgendaContatos.Domain.Exceptions;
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

        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidContactException("name", "O nome é obrigatório.");

        var trimmedEmail = email?.Trim() ?? string.Empty;
        if (!IsValidEmail(trimmedEmail))
            throw new InvalidContactException("email", "E-mail inválido.");

        return new Contact
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Email = trimmedEmail,
            Phone = phone
        };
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

    // Validacao proposital simples: uma unica "@", partes nao vazias, dominio com ponto, sem espacos.
    private static bool IsValidEmail(string email)
    {
        if (email.Length == 0 || email.Any(char.IsWhiteSpace))
            return false;

        var parts = email.Split('@');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
            return false;

        var domain = parts[1];
        return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.');
    }
}
