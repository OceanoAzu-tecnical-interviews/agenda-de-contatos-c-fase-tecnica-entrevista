using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AgendaContatos.Application.Contacts;

namespace AgendaContatos.Api.Tests;

[Collection(ApiCollection.Name)]
public class ImportApiTests : IAsyncLifetime
{
    private const string Header = "nome,email,ddi,telefone";

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public ImportApiTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    public Task InitializeAsync() => _factory.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static string Csv(params string[] rows) => string.Join("\n", new[] { Header }.Concat(rows));

    private async Task<HttpResponseMessage> UploadAsync(string csv, string fileName = "contatos.csv", bool bom = false)
    {
        var bytes = (bom ? Encoding.UTF8.GetPreamble() : []).Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
        return await UploadBytesAsync(bytes, fileName);
    }

    private async Task<HttpResponseMessage> UploadBytesAsync(byte[] bytes, string fileName = "contatos.csv")
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", fileName } };
        return await _client.PostAsync("/api/contacts/import", form);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>Importa um arquivo com uma linha invalida (2) e um conflito (3) e devolve o relatorio.</summary>
    private async Task<JsonElement> ImportWithTwoProblemsAsync()
    {
        await _client.PostAsJsonAsync("/api/contacts",
            new { name = "Ana", email = "ana@email.com", countryCode = "55", phoneNumber = "11911112222" });

        var response = await UploadAsync(Csv(
            "Joao,joao-sem-arroba,55,11987654321",
            "Outra Ana,outra@email.com,55,11911112222"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var reportId = (await JsonAsync(response)).GetProperty("reportId").GetGuid();
        var report = await _client.GetAsync($"/api/imports/{reportId}");
        Assert.Equal(HttpStatusCode.OK, report.StatusCode);
        return await JsonAsync(report);
    }

    private static Guid IssueIdOfLine(JsonElement report, int line)
        => report.GetProperty("issues").EnumerateArray().Single(i => i.GetProperty("line").GetInt32() == line)
            .GetProperty("id").GetGuid();

    private Task<HttpResponseMessage> CorrectAsync(JsonElement report, int line, object body)
        => _client.PutAsJsonAsync(
            $"/api/imports/{report.GetProperty("id").GetGuid()}/issues/{IssueIdOfLine(report, line)}", body);

    private static object Joao(string email = "joao@email.com", string phone = "(11) 98765-4321")
        => new { name = "Joao Souza", email, countryCode = "55", phoneNumber = phone };

    // ---------- POST /api/contacts/import ----------

    [Fact]
    public async Task Import_AllValid_Returns200WithCountsAndNoReport()
    {
        var response = await UploadAsync(Csv("Maria,maria@email.com,55,11987654321"), bom: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal(1, body.GetProperty("imported").GetInt32());
        Assert.Equal(0, body.GetProperty("issues").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("reportId").ValueKind);

        var contacts = await _client.GetFromJsonAsync<List<ContactDto>>("/api/contacts");
        Assert.Single(contacts!);
    }

    [Fact]
    public async Task Import_WithProblems_ReturnsOnlyProblemRowsWithStatusAsTextAndReportId()
    {
        await _client.PostAsJsonAsync("/api/contacts",
            new { name = "Ana", email = "ana@email.com", countryCode = "55", phoneNumber = "11911112222" });

        var response = await UploadAsync(Csv(
            "Maria,maria@email.com,55,11987654321",
            "Joao,joao-sem-arroba,55,11922223333",
            "Outra Ana,outra@email.com,55,11911112222"));

        var body = await JsonAsync(response);
        Assert.Equal(3, body.GetProperty("totalRows").GetInt32());
        Assert.Equal(1, body.GetProperty("imported").GetInt32());
        Assert.Equal(1, body.GetProperty("invalid").GetInt32());
        Assert.Equal(1, body.GetProperty("conflicts").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("reportId").ValueKind);

        var issues = body.GetProperty("issues").EnumerateArray().ToList();
        Assert.Equal(2, issues.Count); // a linha boa nao aparece
        Assert.Equal("Invalid", issues[0].GetProperty("status").GetString());
        Assert.Equal(3, issues[0].GetProperty("line").GetInt32());
        Assert.Equal("Conflict", issues[1].GetProperty("status").GetString());
        Assert.False(issues[0].TryGetProperty("email", out _)); // dado pessoal so no relatorio
    }

    [Fact]
    public async Task Import_SameFileAgain_IgnoresEverythingWithoutReport()
    {
        var csv = Csv("Maria,maria@email.com,55,11987654321");
        await UploadAsync(csv);

        var body = await JsonAsync(await UploadAsync(csv));

        Assert.Equal(0, body.GetProperty("imported").GetInt32());
        Assert.Equal(1, body.GetProperty("ignored").GetInt32());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("reportId").ValueKind);
    }

    [Fact]
    public async Task Import_MissingColumn_Returns400WithLine()
    {
        var response = await UploadAsync("nome,email,telefone\nMaria,maria@email.com,11987654321");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await JsonAsync(response);
        Assert.Contains("ddi", problem.GetProperty("detail").GetString());
        Assert.Equal(1, problem.GetProperty("line").GetInt32());
    }

    [Fact]
    public async Task Import_FileOver2MB_Returns413()
    {
        var response = await UploadBytesAsync(new byte[2 * 1024 * 1024 + 1]);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Import_WithoutFile_Returns400()
    {
        using var form = new MultipartFormDataContent { { new StringContent("x"), "outro" } };

        var response = await _client.PostAsync("/api/contacts/import", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- GET /api/imports/{id} ----------

    [Fact]
    public async Task GetReport_ReturnsRawValuesAndHints()
    {
        var report = await ImportWithTwoProblemsAsync();

        Assert.Equal("contatos.csv", report.GetProperty("fileName").GetString());
        Assert.Equal(1, report.GetProperty("invalid").GetInt32());
        Assert.Equal(1, report.GetProperty("conflicts").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(report.GetProperty("hints").GetProperty("email").GetString()));

        var invalid = report.GetProperty("issues").EnumerateArray().Single(i => i.GetProperty("line").GetInt32() == 2);
        Assert.Equal("joao-sem-arroba", invalid.GetProperty("email").GetString());
        Assert.Equal("Invalid", invalid.GetProperty("status").GetString());
    }

    [Fact]
    public async Task GetReport_UnknownId_Returns404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/imports/{Guid.NewGuid()}")).StatusCode);

    [Fact]
    public async Task GetReport_AfterRetention_Returns404()
    {
        var report = await ImportWithTwoProblemsAsync();
        _factory.Clock.Advance(TimeSpan.FromDays(30) + TimeSpan.FromSeconds(1));

        var response = await _client.GetAsync($"/api/imports/{report.GetProperty("id").GetGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- PUT /api/imports/{id}/issues/{issueId} ----------

    [Fact]
    public async Task Correct_ValidRow_CreatesContactAndResolvesIssue()
    {
        var report = await ImportWithTwoProblemsAsync();

        var response = await CorrectAsync(report, 2, Joao());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var contact = await response.Content.ReadFromJsonAsync<ContactDto>();
        Assert.Equal("5511987654321", contact!.PhoneNormalized);

        var contacts = await _client.GetFromJsonAsync<List<ContactDto>>("/api/contacts");
        Assert.Contains(contacts!, c => c.Id == contact.Id);

        var updated = await JsonAsync(await _client.GetAsync($"/api/imports/{report.GetProperty("id").GetGuid()}"));
        Assert.Equal(1, updated.GetProperty("imported").GetInt32());
        var resolved = updated.GetProperty("issues").EnumerateArray().Single(i => i.GetProperty("line").GetInt32() == 2);
        Assert.Equal("Resolved", resolved.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, resolved.GetProperty("email").ValueKind);
    }

    [Fact]
    public async Task Correct_StillInvalid_Returns400WithFieldAndKeepsIssueOpen()
    {
        var report = await ImportWithTwoProblemsAsync();

        var response = await CorrectAsync(report, 2, Joao(email: "ainda-errado"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("email", (await JsonAsync(response)).GetProperty("field").GetString());

        var again = await JsonAsync(await _client.GetAsync($"/api/imports/{report.GetProperty("id").GetGuid()}"));
        Assert.Equal(0, again.GetProperty("imported").GetInt32());
        var contacts = await _client.GetFromJsonAsync<List<ContactDto>>("/api/contacts");
        Assert.Single(contacts!); // so a Ana
    }

    [Fact]
    public async Task Correct_PhoneTaken_Returns409()
    {
        var report = await ImportWithTwoProblemsAsync();

        var response = await CorrectAsync(report, 3, Joao(phone: "11911112222"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("phone", (await JsonAsync(response)).GetProperty("field").GetString());
    }

    [Fact]
    public async Task Correct_SameIssueTwice_Returns422()
    {
        var report = await ImportWithTwoProblemsAsync();
        await CorrectAsync(report, 2, Joao());

        var response = await CorrectAsync(report, 2, Joao(phone: "(11) 97777-6666"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Correct_UnknownIssue_Returns404()
    {
        var report = await ImportWithTwoProblemsAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/imports/{report.GetProperty("id").GetGuid()}/issues/{Guid.NewGuid()}", Joao());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- DELETE /api/imports/{id} ----------

    [Fact]
    public async Task Discard_Returns204AndReportIsGone()
    {
        var report = await ImportWithTwoProblemsAsync();
        var id = report.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/imports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/imports/{id}")).StatusCode);
    }

    [Fact]
    public async Task Discard_UnknownId_Returns404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/imports/{Guid.NewGuid()}")).StatusCode);
}
