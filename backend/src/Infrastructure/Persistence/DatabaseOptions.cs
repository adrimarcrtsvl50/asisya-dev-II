namespace Asisya.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Migrar y sembrar al arrancar. Útil en desarrollo y pruebas; en despliegues con varias réplicas
    /// lo hace un paso aparte (<c>--migrate-only</c>).
    /// </summary>
    public bool MigrateOnStartup { get; set; }
}

/// <summary>Contraseñas iniciales de las cuentas sembradas. Una cuenta sin contraseña configurada no se crea.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string? AdminPassword { get; set; }

    public string? EditorPassword { get; set; }

    public string? ReaderPassword { get; set; }

    public string? ServicePassword { get; set; }
}
