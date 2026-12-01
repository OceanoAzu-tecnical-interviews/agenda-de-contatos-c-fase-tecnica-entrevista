using AgendaContatos.Infrastructure;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace AgendaContatos.Infrastructure.Tests;

/// <summary>
/// Sobe um SQL Server real em container uma vez para todos os testes e aplica as migrations.
/// Banco real porque o indice unico filtrado se comporta diferente em SQLite/in-memory.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04").Build();

    public ServiceProvider Services { get; private set; } = null!;

    /// <summary>Conexao com o servidor do container (para testes que precisam de um banco proprio).</summary>
    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        Services = new ServiceCollection()
            .AddInfrastructure(_container.GetConnectionString())
            .BuildServiceProvider();

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    /// <summary>Limpa contatos e relatorios entre testes (os paises do seed permanecem).</summary>
    public async Task ResetAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM ImportReports"); // as linhas saem em cascata
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Contacts");
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Users");
    }

    public async Task DisposeAsync()
    {
        await Services.DisposeAsync();
        await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SqlServer";
}
