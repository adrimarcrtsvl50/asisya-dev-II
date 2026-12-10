using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Asisya.Infrastructure.Persistence;

public sealed class DatabaseStartup : IHostedService
{
    private readonly IServiceScopeFactory _scopes;

    public DatabaseStartup(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AsisyaDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        await DatabaseInitializer.SeedAsync(db, passwords, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
