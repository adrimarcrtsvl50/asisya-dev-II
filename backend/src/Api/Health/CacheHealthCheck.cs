using Asisya.Application.Abstractions.Caching;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Asisya.Api.Health;

/// <summary>
/// Comprueba que la caché responda. Si no responde, la API sigue atendiendo sin caché,
/// así que el resultado es «degradado» y no «caído».
/// </summary>
public sealed class CacheHealthCheck(ICatalogCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await cache.ProbeAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Degraded("La caché no responde; la API atiende sin caché.");
}
