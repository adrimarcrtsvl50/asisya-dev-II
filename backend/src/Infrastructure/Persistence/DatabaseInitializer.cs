using Asisya.Application.Abstractions.Security;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin123!";
    public static readonly Guid RackSupplierId = Guid.Parse("8f1b1a4e-6c2d-4a7e-9b11-2d6f0a9c1001");
    public static readonly Guid CloudSupplierId = Guid.Parse("8f1b1a4e-6c2d-4a7e-9b11-2d6f0a9c1002");

    public static async Task SeedAsync(AsisyaDbContext db, IPasswordHasher passwords, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(user => user.Username == AdminUsername, cancellationToken))
        {
            db.Users.Add(new UserAccount
            {
                Id = Guid.NewGuid(),
                Username = AdminUsername,
                PasswordHash = passwords.Hash(AdminPassword),
                Role = "Admin",
                CreatedAt = DateTime.UtcNow
            });
        }

        if (!await db.Suppliers.AnyAsync(cancellationToken))
        {
            db.Suppliers.AddRange(
                new Supplier
                {
                    Id = RackSupplierId,
                    CompanyName = "Andes Rack",
                    ContactName = "Laura Méndez",
                    ContactTitle = "Gerente de cuentas",
                    Address = "Calle 72 # 10-07",
                    City = "Bogotá",
                    Region = "Cundinamarca",
                    PostalCode = "110221",
                    Country = "Colombia",
                    Phone = "+57 601 555 0101",
                    HomePage = "https://andesrack.example"
                },
                new Supplier
                {
                    Id = CloudSupplierId,
                    CompanyName = "Nube Andina",
                    ContactName = "Camilo Ruiz",
                    ContactTitle = "Arquitecto cloud",
                    Address = "Carrera 43A # 1-50",
                    City = "Medellín",
                    Region = "Antioquia",
                    PostalCode = "050021",
                    Country = "Colombia",
                    Phone = "+57 604 555 0199",
                    HomePage = "https://nubeandina.example"
                });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
