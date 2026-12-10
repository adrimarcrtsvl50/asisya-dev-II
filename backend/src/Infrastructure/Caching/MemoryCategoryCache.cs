using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace Asisya.Infrastructure.Caching;

public sealed class MemoryCategoryCache : ICategoryCache
{
    private const string CacheKey = "categories:all";
    private readonly IMemoryCache _cache;

    public MemoryCategoryCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(
        Func<CancellationToken, Task<IReadOnlyList<CategoryDto>>> factory,
        CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(CacheKey, out IReadOnlyList<CategoryDto>? cached) && cached is not null)
        {
            return cached;
        }

        var categories = await factory(cancellationToken);
        _cache.Set(CacheKey, categories, TimeSpan.FromMinutes(5));
        return categories;
    }

    public void Invalidate() => _cache.Remove(CacheKey);
}
