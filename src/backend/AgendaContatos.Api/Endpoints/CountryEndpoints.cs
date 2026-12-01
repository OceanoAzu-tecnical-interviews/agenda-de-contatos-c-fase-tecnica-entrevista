using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Endpoints;

internal static class CountryEndpoints
{
    public static IEndpointRouteBuilder MapCountryEndpoints(this IEndpointRouteBuilder app)
    {
        // Consulta simples de leitura: usa o repositorio direto, sem caso de uso intermediario.
        app.MapGet("/api/countries", async (ICountryRepository countries, CancellationToken ct) =>
            Results.Ok(await countries.ListAsync(ct)))
            .WithTags("Countries");

        return app;
    }
}
