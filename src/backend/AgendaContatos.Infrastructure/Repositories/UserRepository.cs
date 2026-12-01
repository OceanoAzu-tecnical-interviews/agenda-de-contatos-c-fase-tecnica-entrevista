using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Infrastructure.Persistence;
using AgendaContatos.Infrastructure.Persistence.Configurations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    private const int DuplicateIndexError = 2601;
    private const int DuplicateKeyError = 2627;

    public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
        => db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Login == login, ct);

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct = default)
        => db.Users.AnyAsync(u => u.Email == email, ct);

    public async Task AddAsync(User user, CancellationToken ct = default) => await db.Users.AddAsync(user, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateIndexError or DuplicateKeyError })
        {
            var user = ex.Entries.Select(e => e.Entity).OfType<User>().FirstOrDefault();

            // O nome do indice na mensagem do SQL Server diz qual dos dois colidiu.
            var email = ex.InnerException!.Message.Contains(UserConfiguration.EmailIndexName, StringComparison.Ordinal);
            throw email
                ? new UserAlreadyExistsException("email", user?.Email ?? string.Empty)
                : new UserAlreadyExistsException("login", user?.Login ?? string.Empty);
        }
    }
}
