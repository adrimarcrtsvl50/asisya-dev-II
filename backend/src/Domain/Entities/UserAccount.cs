namespace Asisya.Domain.Entities;

public sealed class UserAccount
{
    public Guid Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = "Admin";

    public DateTime CreatedAt { get; set; }
}
