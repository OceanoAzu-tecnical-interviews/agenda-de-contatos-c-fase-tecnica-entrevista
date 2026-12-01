using AgendaContatos.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure.Tests;

/// <summary>
/// A migration que acrescenta nome, e-mail, papel e status precisa funcionar num banco que JA tem usuario
/// (o admin criado antes de existir perfil): o indice unico de e-mail nao pode quebrar.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class UserProfileMigrationTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task ExistingUsers_GetAValidProfile_AndTheUniqueEmailIndexIsCreated()
    {
        var connectionString = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = "MigrationBackfill" }.ConnectionString;
        await using var provider = new ServiceCollection().AddInfrastructure(connectionString).BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync("AddUsers"); // o esquema de ANTES: so login e hash
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Users (Id, Login, PasswordHash, CreatedAt) VALUES (NEWID(), 'admin', 'h1', SYSDATETIMEOFFSET()), (NEWID(), 'gestor@empresa.com', 'h2', SYSDATETIMEOFFSET())");

        await migrator.MigrateAsync(); // ate a mais nova

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("SELECT Login, Name, Email, Role, Status FROM Users ORDER BY Login", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<(string Login, string Name, string Email, string Role, string Status)>();
        while (await reader.ReadAsync())
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));

        Assert.Equal(
            [
                ("admin", "Administrador", "admin@usuario.local", "Admin", "Active"),
                ("gestor@empresa.com", "Administrador", "gestor@empresa.com", "Admin", "Active")
            ],
            rows);
    }
}
