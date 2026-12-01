using AgendaContatos.Application.Auth;
using AgendaContatos.Application.Exceptions;
using AgendaContatos.Domain.Entities;
using AgendaContatos.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AgendaContatos.Infrastructure.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    private const int DuplicateIndexError = 2601;
    private const int DuplicateKeyError = 2627;

    public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
        => db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Login == login, ct);

    public async Task AddAsync(User user, CancellationToken ct = default) => await db.Users.AddAsync(user, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateIndexError or DuplicateKeyError })
        {
            var login = ex.Entries.Select(e => e.Entity).OfType<User>().FirstOrDefault()?.Login ?? string.Empty;
            throw new UserAlreadyExistsException(login);
        }
    }
}
