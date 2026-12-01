namespace AgendaContatos.Application.Exceptions;

/// <summary>Senha correta, mas a conta ainda nao foi ativada por um admin. So aparece depois de acertar a senha. A Api traduz para 403.</summary>
public sealed class AccountPendingException() : Exception("Sua conta aguarda aprovação de um administrador.");
