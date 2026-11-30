using AgendaContatos.Domain.Exceptions;

namespace AgendaContatos.Domain.Normalization;

/// <summary>
/// Regra unica de e-mail para tudo que entra no sistema (formulario, API e CSV): normaliza para
/// minusculas sem espacos nas pontas e valida o formato. E um subconjunto deliberadamente seguro da
/// RFC 5322: sem aspas, comentarios nem caracteres nao-ASCII (e-mails internacionalizados sao rejeitados).
/// O Zod do frontend espelha estas mesmas regras; a autoridade e esta classe.
/// </summary>
public static class EmailNormalizer
{
    private const int MaxTotalLength = 254;
    private const int MaxLocalLength = 64;
    private const int MaxLabelLength = 63;

    public static string Normalize(string? raw)
    {
        var email = (raw ?? string.Empty).Trim().ToLowerInvariant();

        if (email.Length == 0)
            throw Invalid("O e-mail é obrigatório.");

        if (email.Length > MaxTotalLength)
            throw Invalid($"O e-mail deve ter no máximo {MaxTotalLength} caracteres.");

        var at = email.IndexOf('@');
        if (at <= 0 || at != email.LastIndexOf('@') || at == email.Length - 1)
            throw Invalid("O e-mail deve ter o formato nome@dominio.com.");

        ValidateLocalPart(email[..at]);
        ValidateDomain(email[(at + 1)..]);

        return email;
    }

    private static void ValidateLocalPart(string local)
    {
        if (local.Length > MaxLocalLength)
            throw Invalid($"A parte antes do @ deve ter no máximo {MaxLocalLength} caracteres.");

        if (local[0] == '.' || local[^1] == '.' || local.Contains(".."))
            throw Invalid("A parte antes do @ não pode começar ou terminar com ponto, nem ter pontos seguidos.");

        if (!local.All(c => IsLowerAsciiLetter(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-' or '+'))
            throw Invalid("A parte antes do @ aceita apenas letras, números e os símbolos . _ - +");
    }

    private static void ValidateDomain(string domain)
    {
        var labels = domain.Split('.');

        if (labels.Length < 2)
            throw Invalid("O domínio do e-mail deve ter um ponto, como em email.com.");

        foreach (var label in labels)
        {
            // Rotulo vazio acontece com ponto no inicio, no fim ou seguido de outro ponto.
            if (label.Length == 0 || label.Length > MaxLabelLength)
                throw Invalid("O domínio do e-mail é inválido.");

            if (label[0] == '-' || label[^1] == '-')
                throw Invalid("Partes do domínio não podem começar nem terminar com hífen.");

            if (!label.All(c => IsLowerAsciiLetter(c) || char.IsAsciiDigit(c) || c == '-'))
                throw Invalid("O domínio aceita apenas letras, números e hífen.");
        }

        var extension = labels[^1];
        if (extension.Length < 2 || !extension.All(IsLowerAsciiLetter))
            throw Invalid("A extensão do domínio (como .com) deve ter ao menos 2 letras.");
    }

    // char.IsAsciiLetterLower existe no .NET 8; aqui o texto ja esta em minusculas.
    private static bool IsLowerAsciiLetter(char c) => char.IsAsciiLetterLower(c);

    private static InvalidContactException Invalid(string message) => new("email", message);
}
