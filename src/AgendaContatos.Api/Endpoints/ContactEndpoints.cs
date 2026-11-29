using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Endpoints;

internal static class ContactEndpoints
{
    /// <summary>Telefone novo opcional, usado quando o antigo foi ocupado por outro contato.</summary>
    public sealed record RestoreRequest(string? CountryCode, string? PhoneNumber);

    public static IEndpointRouteBuilder MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/contacts").WithTags("Contacts");

        group.MapGet("/", async (ContactService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(ct)));

        group.MapPost("/", async (CreateContactRequest request, ContactService service, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(request, ct);
            return Results.Created($"/api/contacts/{created.Id}", created);
        });

        group.MapDelete("/{id:guid}", async (Guid id, ContactService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        group.MapPost("/{id:guid}/restore", async (
            Guid id, RestoreRequest? request, ContactService service, CancellationToken ct) =>
            Results.Ok(await service.RestoreAsync(id, request?.CountryCode, request?.PhoneNumber, ct)));

        return app;
    }
}
