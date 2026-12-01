namespace AgendaContatos.Domain.Entities;

/// <summary>Admin faz tudo (inclusive a exclusao antecipada). Client usa a area de contatos.</summary>
public enum UserRole
{
    Client = 0,
    Admin = 1
}
