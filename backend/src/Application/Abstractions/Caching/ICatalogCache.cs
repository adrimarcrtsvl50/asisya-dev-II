namespace Asisya.Application.Abstractions.Caching;

public interface ICatalogCache
{
    int ProductVersion { get; }

    Task<T> GetOrCreateAsync<T>(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken);

    void InvalidateProducts();
}
