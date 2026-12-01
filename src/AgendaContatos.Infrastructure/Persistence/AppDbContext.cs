using AgendaContatos.Domain.Entities;
using AgendaContatos.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<ImportReport> ImportReports => Set<ImportReport>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
