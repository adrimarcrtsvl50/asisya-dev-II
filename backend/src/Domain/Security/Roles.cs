namespace Asisya.Domain.Security;

/// <summary>Roles que puede tener una cuenta. Las políticas de la API se definen sobre ellos.</summary>
public static class Roles
{
    public const string Admin = "Admin";

    public const string Editor = "Editor";

    public const string Reader = "Reader";

    public const string Service = "Service";

    public static IReadOnlyCollection<string> All { get; } = [Admin, Editor, Reader, Service];

    public static bool IsKnown(string? role) => role is not null && All.Contains(role, StringComparer.Ordinal);
}
