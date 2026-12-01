using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;
using AgendaContatos.Infrastructure.Auth;
using AgendaContatos.Infrastructure.Persistence;
using AgendaContatos.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        // EnableRetryOnFailure repete a operacao em erros transitorios do SQL Server, em especial o deadlock
        // (erro 1205). Duas importacoes simultaneas inserem as mesmas chaves do indice unico em ordem
        // diferente e o banco escolhe uma como vitima. Violacao de indice unico NAO e transitoria: nao
        // e repetida e segue para o tratamento de conflito.
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(
            connectionString,
            sql => sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(1), errorNumbersToAdd: null)));
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<ICountryRepository, CountryRepository>();
        services.AddScoped<IImportReportRepository, ImportReportRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        return services;
    }
}
