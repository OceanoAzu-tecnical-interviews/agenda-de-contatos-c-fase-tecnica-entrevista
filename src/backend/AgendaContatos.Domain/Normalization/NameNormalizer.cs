using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Normalization;

/// <summary>
/// Normaliza o nome na entrada (formulario, API ou CSV): remove espacos nas pontas e colapsa
/// espacos repetidos. As letras ficam como o usuario digitou ("McDonald", "da", acentos),
/// porque passar para minusculas seria uma perda permanente de informacao.
/// </summary>
public static class NameNormalizer
{
    /// <summary>Mesmo tamanho da coluna no banco; validar aqui evita um erro 500 na gravacao.</summary>
    public const int MaxLength = 200;

    public static string Normalize(string? raw)
    {
        // Split sem separador divide em qualquer espaco (inclusive tab, quebra de linha e NBSP).
        var name = string.Join(' ', (raw ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        if (name.Length == 0)
            throw new InvalidContactException("name", "O nome é obrigatório.");

        if (name.Length > MaxLength)
            throw new InvalidContactException("name", $"O nome deve ter no máximo {MaxLength} caracteres.");

        return name;
    }
}
