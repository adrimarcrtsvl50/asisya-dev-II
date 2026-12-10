namespace Asisya.Infrastructure.Caching;

public sealed class CacheOptions
{
    public const string SectionName = "Cache";

    public const string MemoryProvider = "Memory";

    public const string RedisProvider = "Redis";

    /// <summary><c>Memory</c> (una sola instancia) o <c>Redis</c> (compartida entre réplicas).</summary>
    public string Provider { get; set; } = MemoryProvider;

    /// <summary>Tope de memoria del proveedor en memoria, en megabytes.</summary>
    public int MemorySizeLimitMb { get; set; } = 64;

    /// <summary>Prefijo de las claves en Redis.</summary>
    public string InstanceName { get; set; } = "asisya:";

    public bool UsesRedis => string.Equals(Provider, RedisProvider, StringComparison.OrdinalIgnoreCase);
}
