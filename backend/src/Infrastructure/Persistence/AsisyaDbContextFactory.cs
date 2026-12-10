using Asisya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Asisya.Infrastructure.Persistence;

public sealed class AsisyaDbContextFactory : IDesignTimeDbContextFactory<AsisyaDbContext>
{
    public AsisyaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AsisyaDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=asisya;Username=asisya;Password=asisya")
            .Options;

        return new AsisyaDbContext(options);
    }
}
