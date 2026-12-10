using System.Text.Json;
using Asisya.Application.Abstractions.Caching;
using Asisya.Infrastructure.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Asisya.Infrastructure.Caching;

/// <summary>
/// Caché del catálogo sobre <see cref="IDistributedCache"/>: el mismo código sirve para el almacén en memoria
/// (una instancia) y para Redis (varias réplicas).
/// <para>
/// Cada región tiene un testigo aleatorio que forma parte de la clave de sus entradas. Invalidar la región
/// es cambiar el testigo: las entradas viejas quedan inalcanzables y caducan solas.
/// </para>
/// <para>
/// Si el almacén falla, el catálogo se sirve sin caché y deja de consultarse durante <see cref="RetryAfter"/>,
/// para que cada solicitud no tenga que esperar a que venza su tiempo de espera. Las invalidaciones y las
/// comprobaciones de salud sí lo intentan, pero sin esperarlo más de <see cref="AttemptBudget"/>. Al volver,
/// antes de leer nada guardado se cambian los testigos de todas las regiones: mientras no respondía pudieron
/// perderse invalidaciones, propias o de otras réplicas.
/// </para>
/// </summary>
public sealed class DistributedCatalogCache(
    IDistributedCache cache,
    TimeProvider clock,
    ILogger<DistributedCatalogCache> logger) : ICatalogCache
{
    /// <summary>Tiempo que una solicitud espera antes de volver a probar un almacén que falló.</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Lo máximo que se espera a un almacén que está en pausa. Si ya volvió, responde en milisegundos;
    /// si no, no merece la pena agotar su tiempo de espera.
    /// </summary>
    public static readonly TimeSpan AttemptBudget = TimeSpan.FromMilliseconds(250);

    private const long Available = 0;
    private const string ProbeKey = "health:probe";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DistributedCacheEntryOptions TokenOptions = new();
    private static readonly DistributedCacheEntryOptions ProbeOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10)
    };

    /// <summary>
    /// <see cref="Available"/> mientras el almacén responde. Tras un fallo guarda el instante (en ticks UTC)
    /// a partir del cual una solicitud puede volver a probarlo.
    /// </summary>
    private long _retryAt;

    public async Task<T> GetOrCreateAsync<T>(
        string region,
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(factory);

        // El testigo se lee antes de ir a la base: si otra instancia invalida mientras tanto,
        // lo leído se guarda bajo el testigo viejo y nadie más lo verá.
        var entryKey = await TryBuildEntryKeyAsync(region, key, cancellationToken);
        if (entryKey is not null)
        {
            var cached = await TryReadAsync<T>(entryKey, cancellationToken);
            if (cached is not null)
            {
                CatalogMetrics.CacheHit(region);
                return cached;
            }
        }

        CatalogMetrics.CacheMiss(region);
        var value = await factory(cancellationToken);
        if (entryKey is not null && Volatile.Read(ref _retryAt) == Available)
        {
            await TryWriteAsync(entryKey, value, ttl, cancellationToken);
        }

        return value;
    }

    /// <summary>
    /// Siempre se intenta, aunque el almacén esté en pausa en esta instancia: si ya volvió, las demás réplicas
    /// tienen que dejar de servir lo anterior cuanto antes.
    /// </summary>
    public async Task InvalidateAsync(string region, CancellationToken cancellationToken)
    {
        try
        {
            await AttemptAsync(cache.SetStringAsync(TokenKey(region), NewToken(), TokenOptions, cancellationToken), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Suspend(exception);
        }
    }

    public async Task<bool> ProbeAsync(CancellationToken cancellationToken)
    {
        // La comprobación de salud no espera a que venza la pausa: es la que detecta pronto que el almacén volvió.
        if (!await EnsureAvailableAsync(force: true, cancellationToken))
        {
            return false;
        }

        try
        {
            await cache.SetStringAsync(ProbeKey, "ok", ProbeOptions, cancellationToken);
            return await cache.GetStringAsync(ProbeKey, cancellationToken) == "ok";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Suspend(exception);
            return false;
        }
    }

    private static string TokenKey(string region) => $"token:{region}";

    private static string NewToken() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Indica si se puede usar el almacén. Si estaba en pausa y ya toca volver a probarlo (o se fuerza),
    /// lo intenta una sola solicitud: cambia los testigos de todas las regiones y, si lo consigue, lo reanuda.
    /// </summary>
    private async Task<bool> EnsureAvailableAsync(bool force, CancellationToken cancellationToken)
    {
        var retryAt = Volatile.Read(ref _retryAt);
        if (retryAt == Available)
        {
            return true;
        }

        var now = clock.GetUtcNow();
        if (!force && now.UtcTicks < retryAt)
        {
            return false;
        }

        // Quien gana este cambio hace la prueba; las demás solicitudes siguen sin caché mientras tanto.
        var nextRetry = now.Add(RetryAfter).UtcTicks;
        if (Interlocked.CompareExchange(ref _retryAt, nextRetry, retryAt) != retryAt)
        {
            return Volatile.Read(ref _retryAt) == Available;
        }

        try
        {
            foreach (var region in CacheRegions.All)
            {
                await AttemptAsync(cache.SetStringAsync(TokenKey(region), NewToken(), TokenOptions, cancellationToken), cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug(exception, "La caché sigue sin responder.");
            }

            return false;
        }

        // Si entretanto hubo otro fallo, la pausa nueva se respeta.
        if (Interlocked.CompareExchange(ref _retryAt, Available, nextRetry) == nextRetry)
        {
            logger.LogInformation("La caché vuelve a responder; se descartó lo que tenía guardado.");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Espera una operación contra el almacén. Con la caché en pausa la espera se acota: la operación sigue
    /// su curso por su cuenta, pero quien la pidió no se queda esperando a un almacén que no responde.
    /// </summary>
    private async Task AttemptAsync(Task operation, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _retryAt) == Available)
        {
            await operation;
            return;
        }

        try
        {
            await operation.WaitAsync(AttemptBudget, clock, cancellationToken);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException && !operation.IsCompleted)
        {
            // La operación abandonada terminará (o fallará) más tarde: se observa su resultado para que no quede sin atender.
            _ = operation.ContinueWith(
                static abandoned => _ = abandoned.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            throw;
        }
    }

    private void Suspend(Exception exception)
    {
        var retryAt = clock.GetUtcNow().Add(RetryAfter).UtcTicks;
        if (Interlocked.Exchange(ref _retryAt, retryAt) == Available)
        {
            // Solo se avisa al empezar la pausa, no en cada solicitud que la encuentra.
            logger.LogWarning(exception, "La caché no responde; el catálogo se sirve sin caché hasta que vuelva.");
        }
    }

    private async Task<string?> TryBuildEntryKeyAsync(string region, string key, CancellationToken cancellationToken)
    {
        if (!await EnsureAvailableAsync(force: false, cancellationToken))
        {
            return null;
        }

        try
        {
            var token = await cache.GetStringAsync(TokenKey(region), cancellationToken);
            if (token is null)
            {
                token = NewToken();
                await cache.SetStringAsync(TokenKey(region), token, TokenOptions, cancellationToken);
            }

            return $"{region}:{token}:{key}";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Suspend(exception);
            return null;
        }
    }

    private async Task<T?> TryReadAsync<T>(string entryKey, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            var bytes = await cache.GetAsync(entryKey, cancellationToken);
            return bytes is null ? null : JsonSerializer.Deserialize<T>(bytes, JsonOptions);
        }
        catch (JsonException exception)
        {
            // Una entrada que no se puede leer (por ejemplo, de una versión anterior) se trata como ausente.
            logger.LogWarning(exception, "La entrada de caché {EntryKey} no se pudo interpretar.", entryKey);
            return null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Suspend(exception);
            return null;
        }
    }

    private async Task TryWriteAsync<T>(string entryKey, T value, TimeSpan ttl, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
            var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl };
            await cache.SetAsync(entryKey, bytes, options, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Suspend(exception);
        }
    }
}
