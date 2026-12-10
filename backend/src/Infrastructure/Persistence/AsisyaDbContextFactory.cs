using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Asisya.Infrastructure.Persistence;

/// <summary>
/// Contexto para las herramientas de EF (<c>dotnet ef migrations add</c>). No necesita una base accesible;
/// para <c>dotnet ef database update</c> la cadena se pasa con <c>--connection</c> o con la variable
/// <c>ASISYA_DESIGN_CONNECTION</c>.
/// </summary>
public sealed class AsisyaDbContextFactory : IDesignTimeDbContextFactory<AsisyaDbContext>
{
    private const string ConnectionVariable = "ASISYA_DESIGN_CONNECTION";

    private const string LocalDefault = "Host=localhost;Port=5432;Database=asisya;Username=asisya";

    public AsisyaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = LocalDefault;
        }

        var options = new DbContextOptionsBuilder<AsisyaDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AsisyaDbContext(options);
    }
}
