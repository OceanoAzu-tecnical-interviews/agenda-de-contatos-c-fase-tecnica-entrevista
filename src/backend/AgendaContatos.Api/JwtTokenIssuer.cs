using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AgendaContatos.Application.Auth;
using AgendaContatos.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace AgendaContatos.Api;

/// <summary>Configuracao do JWT. A chave vem de configuracao/ambiente, nunca fixa no codigo.</summary>
internal sealed record JwtSettings(string Key, string Issuer, string Audience, int Minutes)
{
    public const int MinKeyLength = 32;

    public static JwtSettings From(IConfiguration configuration)
    {
        var key = configuration["Auth:JwtKey"];

        // Falha na subida, com mensagem clara, em vez de aceitar uma chave fraca (ou nenhuma) e assinar tokens falsificaveis.
        if (string.IsNullOrWhiteSpace(key) || key.Length < MinKeyLength)
            throw new InvalidOperationException(
                $"Auth:JwtKey nao configurada ou com menos de {MinKeyLength} caracteres (variavel de ambiente Auth__JwtKey).");

        return new JwtSettings(key, "agenda-contatos", "agenda-contatos", Math.Clamp(configuration.GetValue("Auth:TokenMinutes", 60), 1, 24 * 60));
    }

    public SymmetricSecurityKey SecurityKey => new(Encoding.UTF8.GetBytes(Key));
}

internal sealed class JwtTokenIssuer(JwtSettings settings) : ITokenIssuer
{
    public AccessToken Issue(User user, DateTimeOffset now)
    {
        var expires = now.AddMinutes(settings.Minutes);

        var token = new JwtSecurityToken(
            settings.Issuer,
            settings.Audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim("login", user.Login),
                new Claim("name", user.Name),
                new Claim("role", user.Role.ToString())
            ],
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(settings.SecurityKey, SecurityAlgorithms.HmacSha256));

        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
