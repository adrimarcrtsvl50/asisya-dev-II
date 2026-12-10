using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Asisya.Api.Health;

/// <summary>
/// Comprueba que la caché responda. Si no responde, la API sigue atendiendo sin caché,
/// así que el resultado es «degradado» y no «caído».
/// </summary>
public sealed class CacheHealthCheck(IDistributedCache cache) : IHealthCheck
{
    private const string ProbeKey = "health:probe";

    private static readonly DistributedCacheEntryOptions ProbeOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10)
    };

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await cache.SetStringAsync(ProbeKey, "ok", ProbeOptions, cancellationToken);
            var value = await cache.GetStringAsync(ProbeKey, cancellationToken);
            return value == "ok"
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded("La caché no devolvió el valor de prueba.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return HealthCheckResult.Degraded("La caché no responde; la API atiende sin caché.", exception);
        }
    }
}
