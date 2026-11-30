using AgendaContatos.Application.Contacts;
using AgendaContatos.Application.Import;
using AgendaContatos.Infrastructure.Persistence;
using AgendaContatos.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgendaContatos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString));
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<ICountryRepository, CountryRepository>();
        services.AddScoped<IImportReportRepository, ImportReportRepository>();
        return services;
    }
}
