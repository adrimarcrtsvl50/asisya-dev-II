using System.Collections.Concurrent;
using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Catalog;
using Asisya.Infrastructure.Caching;
using Asisya.UnitTests.Support;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Asisya.UnitTests.Infrastructure;

/// <summary>
/// Comportamiento de la caché cuando el almacén deja de responder: las solicitudes no esperan una y otra vez
/// a que venza su tiempo de espera y, al volver, no se sirve nada de lo guardado antes de la interrupción.
/// </summary>
public sealed class CatalogCacheOutageTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(1);

    private readonly SwitchableStore _store = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(TestData.Now));
    private readonly DistributedCatalogCache _cache;
    private int _loads;

    public CatalogCacheOutageTests() =>
        _cache = new DistributedCatalogCache(_store, _clock, NullLogger<DistributedCatalogCache>.Instance);

    private Task<CategoryPicture> Load(CancellationToken cancellationToken)
    {
        _loads++;
        return Task.FromResult(new CategoryPicture(TestData.Png, "image/png"));
    }

    private Task<CategoryPicture> Read(string region = CacheRegions.Products) =>
        _cache.GetOrCreateAsync(region, "a", Ttl, Load, CancellationToken.None);

    [Fact]
    public async Task After_a_failure_the_store_is_left_alone_and_every_request_is_still_answered()
    {
        _store.Available = false;

        await Read();
        var attemptsAfterFirstFailure = _store.Attempts;
        for (var request = 0; request < 25; request++)
        {
            (await Read()).ContentType.Should().Be("image/png");
        }

        attemptsAfterFirstFailure.Should().Be(1, "la primera operación que falla ya pausa la caché");
        _store.Attempts.Should().Be(attemptsAfterFirstFailure, "mientras dura la pausa no se vuelve a consultar el almacén");
        _loads.Should().Be(26, "sin caché, cada solicitud va a la fuente");
    }

    [Fact]
    public async Task While_the_store_is_down_a_request_retries_it_only_once_per_pause()
    {
        _store.Available = false;
        await Read();
        var attempts = _store.Attempts;

        _clock.Advance(DistributedCatalogCache.RetryAfter - TimeSpan.FromSeconds(1));
        await Read();
        _store.Attempts.Should().Be(attempts, "la pausa no ha vencido");

        _clock.Advance(TimeSpan.FromSeconds(2));
        await Read();
        await Read();
        await Read();
        _store.Attempts.Should().Be(attempts + 1, "solo la primera solicitud tras la pausa vuelve a probar");
    }

    [Fact]
    public async Task When_the_store_comes_back_nothing_stored_before_the_outage_is_served()
    {
        await Read();
        await Read();
        _loads.Should().Be(1, "la segunda lectura sale de la caché");

        // El almacén se cae, una escritura no puede invalidar y después vuelve con las entradas de antes.
        _store.Available = false;
        await _cache.InvalidateAsync(CacheRegions.Products, CancellationToken.None);
        _store.Available = true;
        _clock.Advance(DistributedCatalogCache.RetryAfter + TimeSpan.FromSeconds(1));

        await Read();
        _loads.Should().Be(2, "la entrada anterior a la interrupción ya no se usa");

        await Read();
        _loads.Should().Be(2, "y la caché vuelve a funcionar con normalidad");
    }

    [Fact]
    public async Task Recovery_discards_every_region_because_other_instances_may_have_missed_invalidations()
    {
        await Read(CacheRegions.Categories);
        await Read(CacheRegions.Products);
        _loads.Should().Be(2);

        _store.Available = false;
        await Read(CacheRegions.Products);
        _store.Available = true;
        _clock.Advance(DistributedCatalogCache.RetryAfter + TimeSpan.FromSeconds(1));

        await Read(CacheRegions.Categories);
        await Read(CacheRegions.Products);

        _loads.Should().Be(5, "una lectura sin caché durante la caída y dos recargas tras volver");
    }

    [Fact]
    public async Task An_invalidation_is_always_attempted_even_during_the_pause()
    {
        _store.Available = false;
        await Read();
        var attempts = _store.Attempts;

        // El almacén ya volvió, pero esta instancia sigue en pausa: la invalidación tiene que llegar igualmente.
        _store.Available = true;
        await _cache.InvalidateAsync(CacheRegions.Products, CancellationToken.None);

        _store.Attempts.Should().Be(attempts + 1);
        _store.Keys.Should().Contain("token:products");
    }

    [Fact]
    public async Task During_the_pause_nobody_waits_for_a_store_that_does_not_answer()
    {
        _store.Available = false;
        await Read();

        // El almacén ya ni siquiera falla: se queda sin contestar. Ni una escritura ni la comprobación de salud esperan a eso.
        _store.Hangs = true;
        var invalidation = _cache.InvalidateAsync(CacheRegions.Products, CancellationToken.None);
        var probe = _cache.ProbeAsync(CancellationToken.None);
        invalidation.IsCompleted.Should().BeFalse();
        probe.IsCompleted.Should().BeFalse();

        _clock.Advance(DistributedCatalogCache.AttemptBudget + TimeSpan.FromMilliseconds(1));

        await invalidation;
        (await probe).Should().BeFalse();
    }

    [Fact]
    public async Task The_health_probe_detects_the_outage_and_resumes_the_cache_without_waiting_for_the_pause()
    {
        (await _cache.ProbeAsync(CancellationToken.None)).Should().BeTrue();

        _store.Available = false;
        (await _cache.ProbeAsync(CancellationToken.None)).Should().BeFalse();
        (await _cache.ProbeAsync(CancellationToken.None)).Should().BeFalse("cada comprobación vuelve a probar el almacén");

        _store.Available = true;
        (await _cache.ProbeAsync(CancellationToken.None)).Should().BeTrue();

        await Read();
        await Read();
        _loads.Should().Be(1, "tras la comprobación la caché ya está en uso, sin esperar a que venza la pausa");
    }

    [Fact]
    public async Task A_cancelled_request_is_not_mistaken_for_an_outage()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var act = () => _cache.GetOrCreateAsync(CacheRegions.Products, "a", Ttl, Load, cancelled.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        await Read();
        await Read();
        _loads.Should().Be(1, "la caché sigue activa");
    }

    [Fact]
    public async Task An_entry_that_cannot_be_read_is_loaded_again_without_pausing_the_cache()
    {
        await Read();
        _store.Corrupt(key => !key.StartsWith("token:", StringComparison.Ordinal));

        await Read();
        await Read();

        _loads.Should().Be(2, "la entrada ilegible se recarga una vez y vuelve a quedar guardada");
    }

    /// <summary>Almacén en memoria que se puede «caer» y que cuenta cuántas veces se le consulta.</summary>
    private sealed class SwitchableStore : IDistributedCache
    {
        private readonly ConcurrentDictionary<string, byte[]> _entries = new();

        public bool Available { get; set; } = true;

        /// <summary>Con esta opción las operaciones asíncronas no terminan nunca, como un servidor que no contesta.</summary>
        public bool Hangs { get; set; }

        public int Attempts { get; private set; }

        public IEnumerable<string> Keys => _entries.Keys;

        public void Corrupt(Func<string, bool> selector)
        {
            foreach (var key in _entries.Keys.Where(selector).ToList())
            {
                _entries[key] = "{no es json"u8.ToArray();
            }
        }

        public byte[]? Get(string key) => Use(() => _entries.GetValueOrDefault(key));

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(Get(key));
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            Use(() => _entries[key] = value);

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            if (Hangs)
            {
                Attempts++;
                return new TaskCompletionSource().Task;
            }

            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key) => Use(() => key);

        public Task RefreshAsync(string key, CancellationToken token = default)
        {
            Refresh(key);
            return Task.CompletedTask;
        }

        public void Remove(string key) => Use(() => _entries.TryRemove(key, out _));

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            Remove(key);
            return Task.CompletedTask;
        }

        private T Use<T>(Func<T> operation)
        {
            Attempts++;
            return Available ? operation() : throw new TimeoutException("El almacén no responde.");
        }
    }
}
