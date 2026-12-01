using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AgendaContatos.Infrastructure.Persistence;

/// <summary>Usada apenas pelo "dotnet ef" para gerar migrations; nao conecta ao banco.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=AgendaContatos;User Id=sa;Password=design-time-only;TrustServerCertificate=True")
            .Options;

        return new AppDbContext(options);
    }
}
