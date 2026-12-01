using AgendaContatos.Application.Purge;

namespace AgendaContatos.Api.Endpoints;

internal static class PurgeEndpoints
{
    public static IEndpointRouteBuilder MapPurgeEndpoints(this IEndpointRouteBuilder app)
    {
        // Exclusao antecipada: exige token de ADMIN E a senha no corpo (reconfirmada contra o usuario do token).
        app.MapPost("/api/purge/selected", async (
                PurgeSelectedRequest request,
                HttpContext context,
                SelectedPurgeService service,
                ILogger<SelectedPurgeService> logger,
                CancellationToken ct) =>
            {
                var login = context.User.FindFirst("login")?.Value ?? string.Empty;

                var result = await service.PurgeAsync(login, request, ct);

                // Auditoria sem dado pessoal: quem apagou e quantos itens, nunca o conteudo.
                logger.LogInformation(
                    "Expurgo antecipado por {Login}: {Contacts} contato(s), {ImportReports} relatorio(s)",
                    login, result.Contacts, result.ImportReports);

                return Results.Ok(result);
            })
            .RequireAuthorization(AuthPolicies.Admin)
            .WithTags("Purge");

        return app;
    }
}
