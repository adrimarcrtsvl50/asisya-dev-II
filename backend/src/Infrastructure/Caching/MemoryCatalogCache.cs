using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace Asisya.Infrastructure.Caching;

public sealed class MemoryCatalogCache : ICatalogCache
{
    private readonly IMemoryCache _cache;
    private int _productVersion = 1;

    public MemoryCatalogCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public int ProductVersion => Volatile.Read(ref _productVersion);

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        var created = await factory(cancellationToken);
        _cache.Set(key, created, ttl);
        return created;
    }

    public void InvalidateProducts() => Interlocked.Increment(ref _productVersion);
}
