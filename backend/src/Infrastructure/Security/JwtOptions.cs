using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Asisya.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public const int MinimumKeyLength = 32;

    /// <summary>Clave de firma (HMAC-SHA256). No va en archivos versionados: se inyecta por variable de entorno o secreto.</summary>
    public string Key { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public int ExpirationMinutes { get; set; } = 120;

    public TimeSpan Lifetime => TimeSpan.FromMinutes(Math.Max(1, ExpirationMinutes));
}

/// <summary>
/// En desarrollo genera una clave efímera si no hay ninguna configurada. En cualquier otro entorno
/// la aplicación no arranca sin una clave propia.
/// </summary>
public sealed class JwtOptionsSetup(IHostEnvironment environment, ILogger<JwtOptionsSetup> logger)
    : IPostConfigureOptions<JwtOptions>, IValidateOptions<JwtOptions>
{
    // Una sola clave por proceso: las opciones se pueden materializar más de una vez y quien firma
    // y quien valida deben usar siempre la misma.
    private readonly Lazy<string> _developmentKey = new(() =>
    {
        logger.LogWarning(
            "Jwt:Key no está configurada: se generó una clave efímera de desarrollo. Los tokens dejan de valer al reiniciar.");
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    });

    public void PostConfigure(string? name, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!string.IsNullOrWhiteSpace(options.Key) || !environment.IsDevelopment())
        {
            return;
        }

        options.Key = _developmentKey.Value;
    }

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Key) || options.Key.Length < JwtOptions.MinimumKeyLength)
        {
            failures.Add($"Jwt:Key es obligatoria y debe tener al menos {JwtOptions.MinimumKeyLength} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add("Jwt:Issuer es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add("Jwt:Audience es obligatorio.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
