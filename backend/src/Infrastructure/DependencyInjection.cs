using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Asisya.Application.Services;
using Asisya.Infrastructure.Caching;
using Asisya.Infrastructure.Jobs;
using Asisya.Infrastructure.Persistence;
using Asisya.Infrastructure.Persistence.Repositories;
using Asisya.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using StackExchange.Redis;

namespace Asisya.Infrastructure;

public static class DependencyInjection
{
    public const string DefaultConnection = "Default";

    public const string RedisConnection = "Redis";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);
        AddPersistence(services);
        AddSecurity(services);
        AddJobs(services);
        AddCatalogCache(services, configuration);
        return services;
    }

    private static void AddPersistence(IServiceCollection services)
    {
        // La cadena se lee al resolver el servicio, no al registrar: así las pruebas y el contenedor la inyectan después.
        services.AddSingleton(provider =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString(DefaultConnection);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Falta la cadena de conexión ConnectionStrings:Default.");
            }

            return new NpgsqlDataSourceBuilder(connectionString).Build();
        });

        services.AddDbContext<AsisyaDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);
        services.AddOptions<SeedOptions>().BindConfiguration(SeedOptions.SectionName);
        services.AddScoped<DatabaseInitializer>();

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ISupplierRepository, SupplierRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBulkJobRepository, BulkJobRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IProductBulkWriter, ProductBulkWriter>();
    }

    private static void AddSecurity(IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName).ValidateOnStart();
        services.AddSingleton<JwtOptionsSetup>();
        services.AddSingleton<IPostConfigureOptions<JwtOptions>>(provider => provider.GetRequiredService<JwtOptionsSetup>());
        services.AddSingleton<IValidateOptions<JwtOptions>>(provider => provider.GetRequiredService<JwtOptionsSetup>());
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenService>();
    }

    private static void AddJobs(IServiceCollection services)
    {
        services.AddOptions<BulkJobOptions>().BindConfiguration(BulkJobOptions.SectionName);
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<BulkJobOptions>>().Value;
            return new BulkJobPolicy(TimeSpan.FromSeconds(Math.Max(1, options.LeaseSeconds)), Math.Max(1, options.MaxAttempts));
        });
        services.AddSingleton<IBulkJobSignal, BulkJobSignal>();
        services.AddHostedService<BulkJobWorker>();
    }

    private static void AddCatalogCache(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CacheOptions>().BindConfiguration(CacheOptions.SectionName);
        var cacheOptions = configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>() ?? new CacheOptions();

        if (cacheOptions.UsesRedis)
        {
            services.AddStackExchangeRedisCache(_ => { });
            services.AddOptions<RedisCacheOptions>().Configure<IConfiguration>((redis, config) =>
            {
                var connectionString = config.GetConnectionString(RedisConnection);
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    throw new InvalidOperationException("Cache:Provider es Redis pero falta ConnectionStrings:Redis.");
                }

                // Tiempos cortos y sin abortar al conectar: si Redis no responde, la API sigue sin caché.
                var redisOptions = ConfigurationOptions.Parse(connectionString);
                redisOptions.AbortOnConnectFail = false;
                redisOptions.ConnectTimeout = 2000;
                redisOptions.SyncTimeout = 1000;
                redisOptions.AsyncTimeout = 1000;
                redisOptions.ConnectRetry = 1;

                redis.ConfigurationOptions = redisOptions;
                redis.InstanceName = cacheOptions.InstanceName;
            });
        }
        else
        {
            services.AddDistributedMemoryCache(memory =>
                memory.SizeLimit = Math.Max(1, cacheOptions.MemorySizeLimitMb) * 1024L * 1024L);
        }

        services.AddSingleton<ICatalogCache, DistributedCatalogCache>();
    }
}
