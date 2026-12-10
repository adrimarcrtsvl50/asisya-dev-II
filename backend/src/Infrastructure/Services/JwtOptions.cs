namespace Asisya.Infrastructure.Services;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public int ExpirationMinutes { get; set; } = 120;

    public int? ExpirationHours { get; set; }

    public TimeSpan Lifetime => ExpirationHours is > 0
        ? TimeSpan.FromHours(ExpirationHours.Value)
        : TimeSpan.FromMinutes(Math.Max(1, ExpirationMinutes));
}
