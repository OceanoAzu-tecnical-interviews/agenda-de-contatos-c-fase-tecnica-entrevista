namespace AgendaContatos.Application.Exceptions;

/// <summary>Ja existe usuario com este login (o indice unico recusou).</summary>
public sealed class UserAlreadyExistsException(string login) : Exception($"Já existe um usuário com o login '{login}'.")
{
    public string Login { get; } = login;
}
