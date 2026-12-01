using System.Text;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;

namespace AgendaContatos.Api.Endpoints;

internal static class ImportEndpoints
{
    /// <summary>Limite do arquivo enviado. 5.000 linhas cabem com folga; acima disso e abuso ou arquivo errado.</summary>
    public const long MaxFileBytes = 2 * 1024 * 1024;

    /// <summary>So as linhas com problema (a lista inteira de 5.000 nao ajuda ninguem) e os valores sensiveis ficam no relatorio.</summary>
    public sealed record ImportIssueResponse(int Line, string Status, string? Field, string Message);

    public sealed record ImportResponse(
        int TotalRows, int Imported, int Ignored, int Conflicts, int Invalid,
        IReadOnlyList<ImportIssueResponse> Issues, Guid? ReportId);

    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/contacts/import", async (IFormFile? file, ImportReportService service, CancellationToken ct) =>
            {
                if (file is null)
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Arquivo ausente",
                        detail: "Envie o CSV no campo 'file' (multipart/form-data).");

                if (file.Length > MaxFileBytes)
                    return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Arquivo grande demais",
                        detail: $"O arquivo passa de {MaxFileBytes / 1024 / 1024} MB.");

                // UTF-8; o BOM que o Excel coloca e consumido aqui.
                using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                var text = await reader.ReadToEndAsync(ct);

                var outcome = await service.ImportAsync(text, file.FileName, ct);
                var r = outcome.Result;

                return Results.Ok(new ImportResponse(
                    r.TotalRows, r.Imported, r.Ignored, r.Conflicts, r.Invalid,
                    r.Issues.Select(i => new ImportIssueResponse(i.Line, i.Status.ToString(), i.Field, i.Message)).ToList(),
                    outcome.ReportId));
            })
            .DisableAntiforgery() // API sem cookie/sessao: nao ha o que forjar
            .WithTags("Import");

        var group = app.MapGroup("/api/imports").WithTags("Import");

        group.MapGet("/", async (ImportReportService service, CancellationToken ct) =>
                Results.Ok(await service.ListAsync(ct)))
            .RequireAuthorization();

        group.MapGet("/{id:guid}", async (Guid id, ImportReportService service, CancellationToken ct) =>
            Results.Ok(await service.GetAsync(id, ct)));

        group.MapPut("/{id:guid}/issues/{issueId:guid}", async (
            Guid id, Guid issueId, CreateContactRequest correction, ImportReportService service, CancellationToken ct) =>
            Results.Ok(await service.CorrectAsync(id, issueId, correction, ct)));

        group.MapDelete("/{id:guid}", async (Guid id, ImportReportService service, CancellationToken ct) =>
        {
            await service.DiscardAsync(id, ct);
            return Results.NoContent();
        });

        return app;
    }
}
