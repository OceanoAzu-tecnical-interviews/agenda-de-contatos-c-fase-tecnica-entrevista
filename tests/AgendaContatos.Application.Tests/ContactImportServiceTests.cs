using AgendaContatos.Application.Import;
using AgendaContatos.Application.Tests.Fakes;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Domain.ValueObjects;

namespace AgendaContatos.Application.Tests;

public class ContactImportServiceTests
{
    private const string Header = "nome,email,ddi,telefone";

    private readonly FakeContactRepository _contacts = new();
    private readonly ContactImportService _service;

    public ContactImportServiceTests()
    {
        _service = new ContactImportService(_contacts, new FakeCountryRepository("55", "351"));
    }

    private static string Csv(params string[] rows) => string.Join("\n", new[] { Header }.Concat(rows));

    private static Contact Existing(string name, string email, string phone)
        => Contact.Create(name, email, Phone.Create("55", phone));

    [Fact]
    public async Task Import_ValidRows_AreSavedNormalizedInASingleBatch()
    {
        var report = await _service.ImportAsync(Csv(
            "  Maria   Silva ,MARIA@Email.com,55,(11) 98765-4321",
            "Rui,rui@email.com,351,912 345 678"));

        Assert.Equal(2, report.TotalRows);
        Assert.Equal(2, report.Imported);
        Assert.Empty(report.Issues);
        Assert.Equal(1, _contacts.SaveCalls); // um lote so
        Assert.Contains(_contacts.Items, c => c.Name == "Maria Silva" && c.Email == "maria@email.com"
                                                                       && c.Phone.Normalized == "5511987654321");
        Assert.Contains(_contacts.Items, c => c.Phone.Normalized == "351912345678");
    }

    [Fact]
    public async Task Import_HeaderInAnyOrderCaseInsensitiveAndSemicolon_IsAccepted()
    {
        var csv = "Telefone;DDI;Email;Nome\n11987654321;55;maria@email.com;Maria";

        var report = await _service.ImportAsync(csv);

        Assert.Equal(1, report.Imported);
        Assert.Equal("5511987654321", _contacts.Items.Single().Phone.Normalized);
    }

    [Fact]
    public async Task Import_MissingRequiredColumn_RejectsTheWholeFile()
    {
        var ex = await Assert.ThrowsAsync<CsvFormatException>(
            () => _service.ImportAsync("nome,email,telefone\nMaria,maria@email.com,11987654321"));

        Assert.Contains("ddi", ex.Message);
        Assert.Empty(_contacts.Items);
    }

    [Fact]
    public async Task Import_DuplicatedColumnInHeader_RejectsTheWholeFile()
    {
        await Assert.ThrowsAsync<CsvFormatException>(
            () => _service.ImportAsync("nome,email,ddi,telefone,nome\nMaria,maria@email.com,55,11987654321,x"));
    }

    [Fact]
    public async Task Import_ExtraColumnsInHeader_AreIgnored()
    {
        var report = await _service.ImportAsync("nome,email,ddi,telefone,obs\nMaria,maria@email.com,55,11987654321,vip");

        Assert.Equal(1, report.Imported);
    }

    [Fact]
    public async Task Import_RowWithWrongColumnCount_IsInvalidAndTheRestContinues()
    {
        var report = await _service.ImportAsync(Csv(
            "Maria,maria@email.com,55",
            "Joao,joao@email.com,55,21999998888"));

        Assert.Equal(1, report.Imported);
        Assert.Equal(1, report.Invalid);
        var issue = Assert.Single(report.Issues);
        Assert.Equal(2, issue.Line);
        Assert.Equal(ImportStatus.Invalid, issue.Status);
        Assert.Contains("4", issue.Message);
        Assert.Contains("3", issue.Message);
    }

    [Theory]
    [InlineData(",maria@email.com,55,11987654321", "name")]
    [InlineData("Maria,sem-arroba,55,11987654321", "email")]
    [InlineData("Maria,maria@email.com,55,11 88765-4321", "phone")]   // celular sem o 9
    [InlineData("Maria,maria@email.com,55,", "phone")]                // telefone vazio
    [InlineData("Maria,maria@email.com,999,11987654321", "phone")]    // DDI bem formado, mas inexistente
    [InlineData("Maria,maria@email.com,,11987654321", "phone")]       // DDI vazio
    public async Task Import_InvalidRow_IsReportedWithTheFailingField(string row, string expectedField)
    {
        var report = await _service.ImportAsync(Csv(row));

        Assert.Equal(0, report.Imported);
        var issue = Assert.Single(report.Issues);
        Assert.Equal(ImportStatus.Invalid, issue.Status);
        Assert.Equal(expectedField, issue.Field);
        Assert.Equal(2, issue.Line);
        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
    }

    [Fact]
    public async Task Import_ReportsPhysicalLineNumbers_EvenWithBlankLines()
    {
        var csv = Header + "\n\nMaria,maria@email.com,55,11987654321\n\nJoao,sem-arroba,55,21999998888\n";

        var report = await _service.ImportAsync(csv);

        Assert.Equal(1, report.Imported);
        Assert.Equal(5, Assert.Single(report.Issues).Line);
    }

    [Fact]
    public async Task Import_SameContactAlreadyInDatabase_IsIgnored_CaseAndSpacesInsensitive()
    {
        _contacts.Items.Add(Existing("Maria Silva", "maria@email.com", "11987654321"));

        var report = await _service.ImportAsync(Csv("  MARIA   silva ,Maria@Email.com,55,(11) 98765-4321"));

        Assert.Equal(0, report.Imported);
        Assert.Equal(1, report.Ignored);
        Assert.Equal(ImportStatus.Ignored, Assert.Single(report.Issues).Status);
        Assert.Single(_contacts.Items);
    }

    [Fact]
    public async Task Import_SameFileTwice_SecondRunIsFullyIgnored()
    {
        var csv = Csv("Maria,maria@email.com,55,11987654321", "Joao,joao@email.com,55,21999998888");

        var first = await _service.ImportAsync(csv);
        var second = await _service.ImportAsync(csv);

        Assert.Equal(2, first.Imported);
        Assert.Equal(0, second.Imported);
        Assert.Equal(2, second.Ignored);
        Assert.Equal(0, second.Conflicts);
        Assert.Equal(2, _contacts.Items.Count);
    }

    [Fact]
    public async Task Import_PhoneTakenByDifferentContactInDatabase_IsConflict()
    {
        _contacts.Items.Add(Existing("Maria Silva", "maria@email.com", "11987654321"));

        var report = await _service.ImportAsync(Csv("Outra Pessoa,outra@email.com,55,11987654321"));

        Assert.Equal(1, report.Conflicts);
        var issue = Assert.Single(report.Issues);
        Assert.Equal(ImportStatus.Conflict, issue.Status);
        Assert.Equal("phone", issue.Field);
        Assert.Contains("já cadastrado", issue.Message);
        Assert.Single(_contacts.Items);
    }

    [Fact]
    public async Task Import_PhoneOfDeletedContact_IsFree()
    {
        var deleted = Existing("Maria", "maria@email.com", "11987654321");
        deleted.Delete(DateTimeOffset.UtcNow);
        _contacts.Items.Add(deleted);

        var report = await _service.ImportAsync(Csv("Joao,joao@email.com,55,11987654321"));

        Assert.Equal(1, report.Imported);
    }

    [Fact]
    public async Task Import_PhoneRepeatedInsideTheFile_FirstWins_IdenticalIsIgnored_DifferentIsConflict()
    {
        var report = await _service.ImportAsync(Csv(
            "Maria,maria@email.com,55,11987654321",       // linha 2: entra
            "maria,MARIA@email.com,55,(11) 98765-4321",   // linha 3: identica -> ignorada
            "Outra,outra@email.com,55,11987654321"));     // linha 4: dados diferentes -> conflito

        Assert.Equal(1, report.Imported);
        Assert.Equal(1, report.Ignored);
        Assert.Equal(1, report.Conflicts);
        Assert.Equal(new[] { 3, 4 }, report.Issues.Select(i => i.Line));
        Assert.Equal(new[] { ImportStatus.Ignored, ImportStatus.Conflict }, report.Issues.Select(i => i.Status));
        Assert.Equal("Maria", Assert.Single(_contacts.Items).Name);
    }

    [Fact]
    public async Task Import_PhoneFirstSeenOnInvalidRow_DoesNotBlockALaterValidRow()
    {
        var report = await _service.ImportAsync(Csv(
            "Maria,sem-arroba,55,11987654321",            // invalida: nao ocupa o telefone
            "Maria,maria@email.com,55,11987654321"));

        Assert.Equal(1, report.Imported);
        Assert.Equal(1, report.Invalid);
        Assert.Equal(0, report.Conflicts);
    }

    [Fact]
    public async Task Import_RaceOnOnePhone_FallsBackRowByRow_OnlyThatRowBecomesConflict()
    {
        // Outra requisicao ocupou este telefone depois da verificacao: o lote em bloco sera recusado.
        _contacts.RaceOnPhones.Add("5521999998888");

        var report = await _service.ImportAsync(Csv(
            "Maria,maria@email.com,55,11987654321",
            "Joao,joao@email.com,55,21999998888",
            "Ana,ana@email.com,55,31988887777"));

        Assert.Equal(2, report.Imported);
        Assert.Equal(1, report.Conflicts);
        var issue = Assert.Single(report.Issues);
        Assert.Equal(3, issue.Line);
        Assert.Equal(ImportStatus.Conflict, issue.Status);
        Assert.Equal(new[] { "Maria", "Ana" }, _contacts.Items.Select(c => c.Name));
    }

    [Fact]
    public async Task Import_IssuesAreOrderedByLine()
    {
        _contacts.Items.Add(Existing("Maria", "maria@email.com", "11987654321"));

        var report = await _service.ImportAsync(Csv(
            "Joao,sem-arroba,55,21999998888",                // 2 invalida
            "Outro,outro@email.com,55,11987654321",          // 3 conflito (banco)
            "Maria,maria@email.com,55,11987654321",          // 4 ignorada
            "Ana,ana@email.com,55,"));                       // 5 invalida

        Assert.Equal(new[] { 2, 3, 4, 5 }, report.Issues.Select(i => i.Line));
    }

    [Fact]
    public async Task Import_HeaderOnly_ReturnsEmptyReport()
    {
        var report = await _service.ImportAsync(Header + "\n");

        Assert.Equal(0, report.TotalRows);
        Assert.Equal(0, report.Imported);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public async Task Import_MoreRowsThanTheLimit_RejectsTheWholeFile()
    {
        var rows = Enumerable.Range(0, ContactImportService.MaxRows + 1).Select(i => $"P{i},p{i}@email.com,55,11987654321");

        await Assert.ThrowsAsync<CsvFormatException>(() => _service.ImportAsync(Csv(rows.ToArray())));
        Assert.Empty(_contacts.Items);
    }

    [Fact]
    public async Task Import_EmptyFile_ThrowsFormatException()
    {
        await Assert.ThrowsAsync<CsvFormatException>(() => _service.ImportAsync(""));
    }

    [Fact]
    public async Task Import_ProblemRows_CarryTheRawValuesAsTheyCameInTheFile()
    {
        _contacts.Items.Add(Existing("Ana", "ana@email.com", "11911112222"));

        var result = await _service.ImportAsync(Csv(
            " Joao ,joao-sem-arroba,55,11987654321",
            "Outra,outra@email.com,55,(11) 91111-2222"));

        var invalid = result.Issues.Single(i => i.Status == ImportStatus.Invalid);
        Assert.Equal("Joao", invalid.Name); // o parser ja tira os espacos das pontas
        Assert.Equal("joao-sem-arroba", invalid.Email);
        Assert.Equal("55", invalid.CountryCode);
        Assert.Equal("11987654321", invalid.PhoneNumber);

        var conflict = result.Issues.Single(i => i.Status == ImportStatus.Conflict);
        Assert.Equal("(11) 91111-2222", conflict.PhoneNumber); // como veio, nao normalizado
    }
}
