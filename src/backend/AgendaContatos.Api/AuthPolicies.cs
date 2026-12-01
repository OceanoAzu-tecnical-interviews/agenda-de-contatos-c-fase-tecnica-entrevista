namespace AgendaContatos.Api;

internal static class AuthPolicies
{
    /// <summary>Exige o papel Admin (token valido nao basta).</summary>
    public const string Admin = "Admin";
}
