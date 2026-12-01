using AgendaContatos.Application.Auth;

namespace AgendaContatos.Api.Endpoints;

internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/login", async (LoginRequest request, AuthService service, CancellationToken ct) =>
        {
            var token = await service.LoginAsync(request, ct);
            return Results.Ok(new { token = token.Token, expiresAt = token.ExpiresAt });
        });

        // Quem sou eu: o front usa para saber se o token ainda vale.
        group.MapGet("/me", (HttpContext context) =>
                Results.Ok(new
                {
                    login = context.User.FindFirst("login")?.Value,
                    name = context.User.FindFirst("name")?.Value,
                    role = context.User.FindFirst("role")?.Value
                }))
            .RequireAuthorization();

        return app;
    }
}
