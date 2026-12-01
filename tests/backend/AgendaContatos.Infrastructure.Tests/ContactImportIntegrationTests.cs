using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure.Tests;

/// <summary>A importacao contra o SQL Server real: o fake nao prova o comportamento do indice unico.</summary>
[Collection(SqlServerCollection.Name)]
public class ContactImportIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerFixture _fixture;

    public ContactImportIntegrationTests(SqlServerFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => _fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<ImportResult> ImportAsync(string csv)
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var service = new ContactImportService(
            scope.ServiceProvider.GetRequiredService<IContactRepository>(),
            scope.ServiceProvider.GetRequiredService<ICountryRepository>());

        return await service.ImportAsync(csv);
    }

    private async Task<IReadOnlyList<ContactDto>> ListActiveAsync()
    {
        await using var scope = _fixture.Services.CreateAsyncScope();
        var all = await scope.ServiceProvider.GetRequiredService<IContactRepository>().ListActiveAsync();
        return all.Select(ContactDto.From).ToList();
    }

    private static string Csv(IEnumerable<string> rows) => string.Join("\n", new[] { "nome,email,ddi,telefone" }.Concat(rows));

    [Fact]
    public async Task Import_MixedFile_SavesValidRowsReportsTheRest_AndReimportIsIdempotent()
    {
        var csv = Csv(
        [
            "Maria Silva,MARIA@email.com,55,(11) 98765-4321",   // 2 importada
            "Rui,rui@email.com,351,912 345 678",                 // 3 importada (outro pais)
            "Joao,sem-arroba,55,21999998888",                    // 4 invalida
            "Outra,outra@email.com,55,11987654321",              // 5 conflito (mesmo telefone da linha 2)
            "Ana,ana@email.com,55,31988887777",                  // 6 importada
            "Bia,bia@email.com,999,11987654321"                  // 7 invalida (DDI inexistente)
        ]);

        var first = await ImportAsync(csv);

        Assert.Equal(6, first.TotalRows);
        Assert.Equal(3, first.Imported);
        Assert.Equal(1, first.Conflicts);
        Assert.Equal(2, first.Invalid);
        Assert.Equal(new[] { 4, 5, 7 }, first.Issues.Select(i => i.Line));

        var saved = await ListActiveAsync();
        Assert.Equal(new[] { "Ana", "Maria Silva", "Rui" }, saved.Select(c => c.Name));
        Assert.Contains(saved, c => c.Email == "maria@email.com" && c.PhoneNormalized == "5511987654321");

        // Reimportar o MESMO arquivo: as 3 validas viram "ignoradas"; nada novo entra.
        var second = await ImportAsync(csv);

        Assert.Equal(0, second.Imported);
        Assert.Equal(3, second.Ignored);
        Assert.Equal(3, (await ListActiveAsync()).Count);
    }

    [Fact]
    public async Task Import_PhoneOfDeletedContact_CanBeReusedByTheImport()
    {
        await ImportAsync(Csv(["Maria,maria@email.com,55,11987654321"]));
        await using (var scope = _fixture.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IContactRepository>();
            var maria = (await repo.ListActiveAsync()).Single();
            (await repo.GetByIdAsync(maria.Id))!.Delete(DateTimeOffset.UtcNow);
            await repo.SaveChangesAsync();
        }

        var report = await ImportAsync(Csv(["Joao,joao@email.com,55,11987654321"]));

        Assert.Equal(1, report.Imported);
    }

    [Fact]
    public async Task Import_SameFileInParallel_NeverDuplicatesAPhone_AndEveryRowIsImportedExactlyOnce()
    {
        // 4 importacoes simultaneas do mesmo arquivo: todas passam na verificacao ao mesmo tempo e
        // quem barra a duplicidade e o indice unico; o fallback linha a linha garante que nada se perde.
        var csv = Csv(Enumerable.Range(0, 25).Select(i => $"Pessoa {i},p{i}@email.com,55,119{i:D8}"));

        var reports = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => ImportAsync(csv))));

        Assert.Equal(25, reports.Sum(r => r.Imported)); // cada linha entrou uma unica vez, em algum dos 4
        var saved = await ListActiveAsync();
        Assert.Equal(25, saved.Count);
        Assert.Equal(25, saved.Select(c => c.PhoneNormalized).Distinct().Count());
    }
}
