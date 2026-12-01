namespace AgendaContatos.Application.Exceptions;

/// <summary>Ja existe usuario com este login ou e-mail (o indice unico recusou). <see cref="Field"/> diz qual dos dois.</summary>
public sealed class UserAlreadyExistsException(string field, string value)
    : Exception(field == "email" ? "Este e-mail já está cadastrado." : "Este login já está em uso.")
{
    public string Field { get; } = field;
    public string Value { get; } = value;
}
