namespace AgendaContatos.Application.Exceptions;

/// <summary>Ja existe contato ativo com este telefone. A Api traduz para 409 Conflict.</summary>
public sealed class PhoneAlreadyRegisteredException : Exception
{
    public PhoneAlreadyRegisteredException(string normalizedPhone)
        : base("Número de telefone já cadastrado. Corrija e tente novamente.")
    {
        NormalizedPhone = normalizedPhone;
    }

    public string NormalizedPhone { get; }
}
