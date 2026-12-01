namespace AgendaContatos.Application.Exceptions;

/// <summary>Pedido de expurgo mal formado (nada selecionado ou itens demais). A Api traduz para 400.</summary>
public sealed class InvalidPurgeRequestException(string message) : Exception(message);
