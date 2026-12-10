using System.Text;
using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using Asisya.Domain.Security;
using Asisya.Infrastructure.Caching;
using Asisya.Infrastructure.Jobs;
using Asisya.Infrastructure.Persistence;
using Asisya.Infrastructure.Security;
using Asisya.UnitTests.Support;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Moq;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace Asisya.UnitTests.Infrastructure;

public sealed class JwtTokenServiceTests
{
    private static readonly JwtOptions Settings = new()
    {
        Key = "clave-de-prueba-para-firmar-tokens-0123456789",
        Issuer = "asisya",
        Audience = "asisya-clients",
        ExpirationMinutes = 90
    };

    private readonly JwtTokenService _service = new(MsOptions.Create(Settings), new FakeTimeProvider(new DateTimeOffset(TestData.Now)));

    [Fact]
    public void Token_carries_identity_role_and_expiry()
    {
        var user = TestData.User("editor", Roles.Editor);

        var token = _service.Create(user);
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.AccessToken);

        token.ExpiresAt.Should().Be(TestData.Now.AddMinutes(90));
        jwt.ValidTo.Should().Be(TestData.Now.AddMinutes(90));
        jwt.Issuer.Should().Be("asisya");
        jwt.Audiences.Should().Contain("asisya-clients");
        jwt.Alg.Should().Be(SecurityAlgorithms.HmacSha256);
        jwt.GetClaim("sub").Value.Should().Be(user.Id.ToString());
        jwt.GetClaim(JwtTokenService.NameClaim).Value.Should().Be("editor");
        jwt.GetClaim(JwtTokenService.RoleClaim).Value.Should().Be(Roles.Editor);
        jwt.GetClaim("jti").Value.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Token_is_valid_only_with_the_signing_key()
    {
        var token = _service.Create(TestData.User()).AccessToken;
        var handler = new JsonWebTokenHandler();

        var valid = await handler.ValidateTokenAsync(token, Parameters(Settings.Key));
        var forged = await handler.ValidateTokenAsync(token, Parameters("otra-clave-distinta-de-al-menos-32-caracteres"));

        valid.IsValid.Should().BeTrue();
        forged.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Each_token_has_its_own_identifier()
    {
        var handler = new JsonWebTokenHandler();
        var user = TestData.User();

        var first = handler.ReadJsonWebToken(_service.Create(user).AccessToken).GetClaim("jti").Value;
        var second = handler.ReadJsonWebToken(_service.Create(user).AccessToken).GetClaim("jti").Value;

        first.Should().NotBe(second);
    }

    private static TokenValidationParameters Parameters(string key) => new()
    {
        ValidIssuer = Settings.Issuer,
        ValidAudience = Settings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        ValidateLifetime = false
    };
}

public sealed class JwtOptionsSetupTests
{
    private static JwtOptionsSetup Setup(string environmentName)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(host => host.EnvironmentName).Returns(environmentName);
        return new JwtOptionsSetup(environment.Object, NullLogger<JwtOptionsSetup>.Instance);
    }

    private static JwtOptions Valid() => new() { Key = new string('k', 40), Issuer = "asisya", Audience = "clientes" };

    [Fact]
    public void Development_gets_an_ephemeral_key_when_none_is_configured()
    {
        var setup = Setup(Environments.Development);
        var options = Valid();
        options.Key = string.Empty;

        setup.PostConfigure(null, options);

        options.Key.Length.Should().BeGreaterThanOrEqualTo(JwtOptions.MinimumKeyLength);
        setup.Validate(null, options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Development_uses_the_same_ephemeral_key_every_time_the_options_are_built()
    {
        var setup = Setup(Environments.Development);
        var first = Valid();
        var second = Valid();
        first.Key = string.Empty;
        second.Key = string.Empty;

        setup.PostConfigure(null, first);
        setup.PostConfigure(null, second);

        second.Key.Should().Be(first.Key, "quien firma y quien valida pueden recibir instancias distintas de las opciones");
    }

    [Fact]
    public void Production_refuses_to_start_without_a_key()
    {
        var setup = Setup(Environments.Production);
        var options = Valid();
        options.Key = string.Empty;

        setup.PostConfigure(null, options);
        var result = setup.Validate(null, options);

        options.Key.Should().BeEmpty();
        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("Jwt:Key es obligatoria");
    }

    [Fact]
    public void A_configured_key_is_never_replaced()
    {
        var options = Valid();
        var original = options.Key;

        Setup(Environments.Development).PostConfigure(null, options);

        options.Key.Should().Be(original);
    }

    [Fact]
    public void Validation_reports_short_keys_and_missing_issuer_or_audience()
    {
        var options = new JwtOptions { Key = "corta", Issuer = " ", Audience = "" };

        var result = Setup(Environments.Production).Validate(null, options);

        result.Failures.Should().HaveCount(3);
        new JwtOptions { ExpirationMinutes = 0 }.Lifetime.Should().Be(TimeSpan.FromMinutes(1));
    }
}

public sealed class IdentityPasswordHasherTests
{
    private readonly IdentityPasswordHasher _hasher = new();

    [Fact]
    public void Hash_is_salted_and_verifies_only_the_right_password()
    {
        var first = _hasher.Hash("Admin123!");
        var second = _hasher.Hash("Admin123!");

        first.Should().NotBe(second).And.NotContain("Admin123!");
        _hasher.Verify(first, "Admin123!").Should().BeTrue();
        _hasher.Verify(first, "admin123!").Should().BeFalse();
    }
}

public sealed class DistributedCatalogCacheTests
{
    private readonly DistributedCatalogCache _cache = new(
        new MemoryDistributedCache(MsOptions.Create(new MemoryDistributedCacheOptions())),
        TimeProvider.System,
        NullLogger<DistributedCatalogCache>.Instance);

    private int _calls;

    private Task<CategoryPicture> Load(CancellationToken cancellationToken)
    {
        _calls++;
        return Task.FromResult(new CategoryPicture(TestData.Png, "image/png"));
    }

    [Fact]
    public async Task Second_read_comes_from_the_cache()
    {
        var first = await _cache.GetOrCreateAsync(CacheRegions.Categories, "picture:1", TimeSpan.FromMinutes(1), Load, CancellationToken.None);
        var second = await _cache.GetOrCreateAsync(CacheRegions.Categories, "picture:1", TimeSpan.FromMinutes(1), Load, CancellationToken.None);

        _calls.Should().Be(1);
        second.Should().BeEquivalentTo(first);
        second.Content.Should().Equal(TestData.Png);
    }

    [Fact]
    public async Task Invalidating_a_region_forces_a_reload_of_that_region_only()
    {
        await _cache.GetOrCreateAsync(CacheRegions.Categories, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);
        await _cache.GetOrCreateAsync(CacheRegions.Products, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);

        await _cache.InvalidateAsync(CacheRegions.Products, CancellationToken.None);
        await _cache.GetOrCreateAsync(CacheRegions.Categories, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);
        _calls.Should().Be(2, "la región de categorías sigue vigente");

        await _cache.GetOrCreateAsync(CacheRegions.Products, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);
        _calls.Should().Be(3, "la región de productos se invalidó");
    }

    [Fact]
    public async Task Different_keys_do_not_share_entries()
    {
        await _cache.GetOrCreateAsync(CacheRegions.Products, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);
        await _cache.GetOrCreateAsync(CacheRegions.Products, "b", TimeSpan.FromMinutes(1), Load, CancellationToken.None);

        _calls.Should().Be(2);
    }

    [Fact]
    public async Task Pages_and_read_models_survive_the_round_trip()
    {
        var model = TestData.ReadModel(version: 77);
        var page = new PagedResultDto<ProductListItemDto>
        {
            Items = [new ProductListItemDto(model.Id, "Atlas", model.SupplierId, "Nube", model.CategoryId, "CLOUD", "1 h", 15.5m, 3, 1, 2, true, TestData.Now)],
            Page = 3,
            PageSize = 25,
            TotalCount = 80
        };

        await _cache.GetOrCreateAsync(CacheRegions.Products, "page", TimeSpan.FromMinutes(1), _ => Task.FromResult(page), CancellationToken.None);
        await _cache.GetOrCreateAsync(CacheRegions.Products, "model", TimeSpan.FromMinutes(1), _ => Task.FromResult(model), CancellationToken.None);
        var cachedPage = await _cache.GetOrCreateAsync<PagedResultDto<ProductListItemDto>>(
            CacheRegions.Products, "page", TimeSpan.FromMinutes(1), _ => throw new InvalidOperationException("debía estar en caché"), CancellationToken.None);
        var cachedModel = await _cache.GetOrCreateAsync<ProductReadModel>(
            CacheRegions.Products, "model", TimeSpan.FromMinutes(1), _ => throw new InvalidOperationException("debía estar en caché"), CancellationToken.None);

        cachedPage.Should().BeEquivalentTo(page);
        cachedPage.TotalPages.Should().Be(4);
        cachedModel.Should().BeEquivalentTo(model);
    }

    [Fact]
    public async Task A_failing_store_never_breaks_the_request()
    {
        var broken = new Mock<IDistributedCache>();
        broken.Setup(store => store.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("sin respuesta"));
        broken.Setup(store => store.SetAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<DistributedCacheEntryOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("sin respuesta"));
        var cache = new DistributedCatalogCache(broken.Object, TimeProvider.System, NullLogger<DistributedCatalogCache>.Instance);

        var value = await cache.GetOrCreateAsync(CacheRegions.Products, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);
        await cache.InvalidateAsync(CacheRegions.Products, CancellationToken.None);

        value.ContentType.Should().Be("image/png");
        _calls.Should().Be(1);
    }

    [Fact]
    public async Task A_store_that_fails_only_on_writes_still_returns_the_value()
    {
        var readOnly = new Mock<IDistributedCache>();
        readOnly.Setup(store => store.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) => key.StartsWith("token:", StringComparison.Ordinal) ? "abc"u8.ToArray() : null);
        readOnly.Setup(store => store.SetAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<DistributedCacheEntryOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("sin respuesta"));
        var cache = new DistributedCatalogCache(readOnly.Object, TimeProvider.System, NullLogger<DistributedCatalogCache>.Instance);

        var value = await cache.GetOrCreateAsync(CacheRegions.Products, "a", TimeSpan.FromMinutes(1), Load, CancellationToken.None);

        value.Content.Should().Equal(TestData.Png);
    }

    [Fact]
    public void Cache_options_recognise_the_redis_provider()
    {
        new CacheOptions().UsesRedis.Should().BeFalse();
        new CacheOptions { Provider = "redis" }.UsesRedis.Should().BeTrue();
    }
}

public sealed class LikePatternTests
{
    [Theory]
    [InlineData("atlas", "atlas")]
    [InlineData("100%", "100\\%")]
    [InlineData("a_b", "a\\_b")]
    [InlineData("c:\\x", "c:\\\\x")]
    public void Escape_turns_wildcards_into_literals(string value, string expected) =>
        LikePattern.Escape(value).Should().Be(expected);

    [Fact]
    public void Contains_wraps_the_escaped_text_and_exact_does_not()
    {
        LikePattern.Contains("50%_off").Should().Be("%50\\%\\_off%");
        LikePattern.Exact("CLOUD_1").Should().Be("CLOUD\\_1");
    }
}

public sealed class BulkJobBackgroundTests
{
    [Fact]
    public async Task Signal_wakes_the_waiter_and_merges_repeated_notifications()
    {
        using var signal = new BulkJobSignal();
        signal.Notify();
        signal.Notify();

        var wait = signal.WaitAsync(TimeSpan.FromSeconds(30), CancellationToken.None);

        (await Task.WhenAny(wait, Task.Delay(TimeSpan.FromSeconds(5)))).Should().BeSameAs(wait);
    }

    [Fact]
    public async Task Signal_returns_after_the_timeout_when_nobody_notifies()
    {
        using var signal = new BulkJobSignal();

        var act = () => signal.WaitAsync(TimeSpan.FromMilliseconds(20), CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Worker_keeps_polling_after_a_failure_and_stops_when_asked()
    {
        var processor = new FlakyProcessor();
        using var signal = new BulkJobSignal();
        await using var provider = new ServiceCollection().AddScoped<IBulkJobProcessor>(_ => processor).BuildServiceProvider();
        using var worker = new BulkJobWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            signal,
            MsOptions.Create(new BulkJobOptions { PollIntervalSeconds = 0.1 }),
            NullLogger<BulkJobWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await processor.ThirdCall.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await worker.StopAsync(CancellationToken.None);

        processor.Calls.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public async Task Worker_does_nothing_when_it_is_disabled()
    {
        var processor = new FlakyProcessor();
        using var signal = new BulkJobSignal();
        await using var provider = new ServiceCollection().AddScoped<IBulkJobProcessor>(_ => processor).BuildServiceProvider();
        using var worker = new BulkJobWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            signal,
            MsOptions.Create(new BulkJobOptions { WorkerEnabled = false }),
            NullLogger<BulkJobWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;
        await worker.StopAsync(CancellationToken.None);

        processor.Calls.Should().Be(0);
    }

    /// <summary>Primera llamada: hay trabajo. Segunda: falla. Después: cola vacía.</summary>
    private sealed class FlakyProcessor : IBulkJobProcessor
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public TaskCompletionSource ThirdCall { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _calls);
            if (call >= 3)
            {
                ThirdCall.TrySetResult();
            }

            return call switch
            {
                1 => Task.FromResult(true),
                2 => throw new InvalidOperationException("fallo transitorio"),
                _ => Task.FromResult(false)
            };
        }
    }
}
