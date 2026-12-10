using Asisya.Application.Abstractions.Persistence;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AsisyaDbContext _db;

    public UserRepository(AsisyaDbContext db)
    {
        _db = db;
    }

    public Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        _db.Users.AsNoTracking().FirstOrDefaultAsync(
            user => user.Username.ToUpper() == username.ToUpper(),
            cancellationToken);
}
