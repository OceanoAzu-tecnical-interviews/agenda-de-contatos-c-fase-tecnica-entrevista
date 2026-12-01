namespace AgendaContatos.Application.Exceptions;

/// <summary>
/// Login ou senha incorretos. A mensagem e SEMPRE a mesma, exista o usuario ou nao, para a resposta nao
/// ajudar quem tenta descobrir logins validos. A Api traduz para 401.
/// </summary>
public sealed class InvalidCredentialsException() : Exception("Login ou senha inválidos.");
