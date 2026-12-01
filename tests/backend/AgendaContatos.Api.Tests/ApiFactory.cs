using AgendaContatos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace AgendaContatos.Api.Tests;

/// <summary>Sobe a Api inteira sobre um SQL Server real em container, com relogio controlavel.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04").Build();

    public const string AdminLogin = "admin";
    public const string AdminPassword = "Teste_Admin_123";
    public const string ClientLogin = "cliente";
    public const string ClientPassword = "Teste_Cliente_123";

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero));

    public async Task InitializeAsync() => await _container.StartAsync();

    async Task IAsyncLifetime.DisposeAsync() => await _container.DisposeAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _container.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Auth:AdminLogin", AdminLogin);
        builder.UseSetting("Auth:AdminPassword", AdminPassword);
        builder.UseSetting("Auth:AdminEmail", "admin@agenda.local");
        builder.UseSetting("Auth:ClientLogin", ClientLogin);
        builder.UseSetting("Auth:ClientPassword", ClientPassword);
        builder.UseSetting("Auth:ClientEmail", "cliente@agenda.local");
        builder.UseSetting("Auth:JwtKey", "chave-somente-para-testes-com-32-ou-mais-caracteres");
        builder.UseSetting("Purge:Enabled", "false"); // os testes chamam o PurgeService quando querem
        builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    public async Task ResetAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM ImportReports"); // as linhas saem em cascata
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Contacts");
        // Mantem so os dois usuarios da semente; os que os testes cadastraram saem.
        await db.Database.ExecuteSqlRawAsync("DELETE FROM Users WHERE Login NOT IN ('admin', 'cliente')");
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
