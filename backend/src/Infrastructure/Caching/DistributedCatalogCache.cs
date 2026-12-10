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
/// es cambiar el testigo: las entradas viejas quedan inalcanzables y caducan solas. Si el almacén falla,
/// la operación continúa sin caché.
/// </para>
/// </summary>
public sealed class DistributedCatalogCache(IDistributedCache cache, ILogger<DistributedCatalogCache> logger) : ICatalogCache
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DistributedCacheEntryOptions TokenOptions = new();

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
        if (entryKey is not null)
        {
            await TryWriteAsync(entryKey, value, ttl, cancellationToken);
        }

        return value;
    }

    public async Task InvalidateAsync(string region, CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetStringAsync(TokenKey(region), NewToken(), TokenOptions, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "No se pudo invalidar la región {Region} de la caché.", region);
        }
    }

    private static string TokenKey(string region) => $"token:{region}";

    private static string NewToken() => Guid.NewGuid().ToString("N");

    private async Task<string?> TryBuildEntryKeyAsync(string region, string key, CancellationToken cancellationToken)
    {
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
            logger.LogWarning(exception, "La caché no responde; la región {Region} se sirve sin caché.", region);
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
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "No se pudo leer la entrada de caché {EntryKey}.", entryKey);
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
            logger.LogWarning(exception, "No se pudo guardar la entrada de caché {EntryKey}.", entryKey);
        }
    }
}
