namespace AgendaContatos.Domain.Entities;

/// <summary>Admin faz tudo (inclusive a exclusao antecipada e aprovar contas). Client usa a area de contatos.</summary>
public enum UserRole
{
    Client = 0,
    Admin = 1
}

/// <summary>Conta nova (cadastro aberto) nasce Pending e so loga depois que um admin ativar.</summary>
public enum UserStatus
{
    Pending = 0,
    Active = 1
}
