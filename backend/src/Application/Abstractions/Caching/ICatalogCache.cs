namespace Asisya.Application.Abstractions.Caching;

/// <summary>
/// Caché del catálogo organizada por regiones. Invalidar una región deja inaccesible todo lo guardado en ella,
/// en esta instancia y en las demás cuando el almacén es compartido.
/// </summary>
public interface ICatalogCache
{
    Task<T> GetOrCreateAsync<T>(
        string region,
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
        where T : class;

    Task InvalidateAsync(string region, CancellationToken cancellationToken);

    /// <summary>
    /// Comprueba que el almacén responde. Si la caché estaba en pausa por un fallo anterior, es también
    /// el momento en que se reanuda.
    /// </summary>
    Task<bool> ProbeAsync(CancellationToken cancellationToken);
}

public static class CacheRegions
{
    public const string Products = "products";

    public const string Categories = "categories";

    public static IReadOnlyCollection<string> All { get; } = [Products, Categories];
}
