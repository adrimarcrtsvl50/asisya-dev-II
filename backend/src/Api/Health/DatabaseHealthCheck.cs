using Asisya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Asisya.Api.Health;

/// <summary>
/// La instancia está lista cuando llega a la base y el esquema ya tiene todas sus migraciones.
/// Así una réplica nueva no recibe tráfico antes de que el paso de migración haya terminado.
/// </summary>
public sealed class DatabaseHealthCheck(AsisyaDbContext db, SchemaState schema) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await db.Database.CanConnectAsync(cancellationToken))
            {
                return HealthCheckResult.Unhealthy("No hay conexión con la base de datos.");
            }

            if (!schema.IsCurrent)
            {
                var pending = await db.Database.GetPendingMigrationsAsync(cancellationToken);
                if (pending.Any())
                {
                    return HealthCheckResult.Unhealthy("El esquema tiene migraciones pendientes; falta ejecutar el paso de migración.");
                }

                schema.MarkCurrent();
            }

            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("No se pudo consultar la base de datos.", exception);
        }
    }
}

/// <summary>
/// Recuerda que el esquema ya está al día. Las migraciones solo avanzan con un despliegue nuevo,
/// así que basta comprobarlo una vez por proceso y no en cada sondeo.
/// </summary>
public sealed class SchemaState
{
    private volatile bool _isCurrent;

    public bool IsCurrent => _isCurrent;

    public void MarkCurrent() => _isCurrent = true;
}
