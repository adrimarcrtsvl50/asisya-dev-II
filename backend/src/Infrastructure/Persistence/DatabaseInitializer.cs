using Asisya.Application.Abstractions.Security;
using Asisya.Application.Common;
using Asisya.Domain.Entities;
using Asisya.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Asisya.Infrastructure.Persistence;

/// <summary>Aplica las migraciones y siembra los datos mínimos: cuentas por rol y proveedores.</summary>
public sealed class DatabaseInitializer(
    AsisyaDbContext db,
    IPasswordHasher passwords,
    IOptions<SeedOptions> seed,
    TimeProvider clock,
    ILogger<DatabaseInitializer> logger)
{
    public const string AdminUsername = "admin";

    public const string EditorUsername = "editor";

    public const string ReaderUsername = "lector";

    public const string ServiceUsername = "servicio";

    public static readonly Guid RackSupplierId = Guid.Parse("8f1b1a4e-6c2d-4a7e-9b11-2d6f0a9c1001");

    public static readonly Guid CloudSupplierId = Guid.Parse("8f1b1a4e-6c2d-4a7e-9b11-2d6f0a9c1002");

    public async Task MigrateAndSeedAsync(CancellationToken cancellationToken)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Count();
        await db.Database.MigrateAsync(cancellationToken);
        await SeedUsersAsync(cancellationToken);
        await SeedSuppliersAsync(cancellationToken);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Base de datos lista: {Applied} migraciones aplicadas en este paso, {Total} en total; datos iniciales verificados.",
                pending,
                db.Database.GetMigrations().Count());
        }
    }

    private async Task SeedUsersAsync(CancellationToken cancellationToken)
    {
        var settings = seed.Value;
        (string Username, string? Password, string Role)[] accounts =
        [
            (AdminUsername, settings.AdminPassword, Roles.Admin),
            (EditorUsername, settings.EditorPassword, Roles.Editor),
            (ReaderUsername, settings.ReaderPassword, Roles.Reader),
            (ServiceUsername, settings.ServicePassword, Roles.Service)
        ];

        var existing = await db.Users.Select(user => new { user.Username, user.Role }).ToListAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.AdminPassword) && !existing.Exists(user => user.Role == Roles.Admin))
        {
            throw new InvalidOperationException(
                "No hay ninguna cuenta de administrador. Configura Seed:AdminPassword para crear la primera.");
        }

        var now = clock.GetStorableUtcNow();
        foreach (var (username, password, role) in accounts)
        {
            if (existing.Exists(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("La cuenta {Username} no se crea: no tiene contraseña configurada.", username);
                }

                continue;
            }

            db.Users.Add(UserAccount.Create(Guid.NewGuid(), username, passwords.Hash(password), role, now));
        }

        await SaveIgnoringDuplicatesAsync(cancellationToken);
    }

    private async Task SeedSuppliersAsync(CancellationToken cancellationToken)
    {
        if (await db.Suppliers.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Suppliers.AddRange(
            Supplier.Create(
                RackSupplierId,
                "Andes Rack",
                "Laura Méndez",
                "Bogotá",
                "Colombia",
                contactTitle: "Gerente de cuentas",
                address: "Calle 72 # 10-07",
                region: "Cundinamarca",
                postalCode: "110221",
                phone: "+57 601 555 0101",
                homePage: "https://andesrack.example"),
            Supplier.Create(
                CloudSupplierId,
                "Nube Andina",
                "Camilo Ruiz",
                "Medellín",
                "Colombia",
                contactTitle: "Arquitecto cloud",
                address: "Carrera 43A # 1-50",
                region: "Antioquia",
                postalCode: "050021",
                phone: "+57 604 555 0199",
                homePage: "https://nubeandina.example"));

        await SaveIgnoringDuplicatesAsync(cancellationToken);
    }

    /// <summary>Si otra instancia sembró lo mismo a la vez, la base rechaza el duplicado y aquí no pasa nada.</summary>
    private async Task SaveIgnoringDuplicatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            logger.LogInformation("La semilla ya estaba aplicada por otra instancia.");
            db.ChangeTracker.Clear();
        }
    }
}
