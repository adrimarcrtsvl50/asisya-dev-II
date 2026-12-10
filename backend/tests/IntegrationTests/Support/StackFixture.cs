using System.Net;
using System.Net.Http.Headers;
using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Security;
using Asisya.Domain.Entities;
using Asisya.Domain.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Asisya.IntegrationTests.Support;

/// <summary>
/// Levanta una sola vez PostgreSQL y Redis reales en contenedores y una instancia de la API sobre ellos.
/// Las pruebas pueden pedir más instancias para comprobar el comportamiento con varias réplicas.
/// </summary>
public sealed class StackFixture : IAsyncLifetime
{
    public const string JwtKey = "clave-exclusiva-de-las-pruebas-de-integracion-0123456789";
    public const string AdminPassword = "Admin123!";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("asisya_test")
        .WithUsername("asisya")
        .WithPassword("asisya")
        // El contenedor de pruebas arranca con la confirmación asíncrona para ir más rápido. Se vuelve a la
        // de por defecto, como en un despliegue real: el mantenimiento que sigue a una carga depende de ella.
        .WithCommand("-c", "synchronous_commit=on")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    private Respawner? _respawner;

    /// <summary>Instancia principal. Su trabajador de cargas está apagado para que las pruebas controlen la cola.</summary>
    public ApiFactory Api { get; private set; } = null!;

    public string ConnectionString => _postgres.GetConnectionString();

    public string RedisConnectionString => _redis.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _redis.StartAsync();

        Api = CreateFactory();
        _ = Api.Services;

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = [new Table("__EFMigrationsHistory"), new Table("users"), new Table("suppliers")]
        });
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }

    /// <summary>Crea otra instancia de la API sobre la misma base y el mismo Redis.</summary>
    public ApiFactory CreateFactory(
        IReadOnlyDictionary<string, string?>? overrides = null,
        string environment = "Development")
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = ConnectionString,
            ["ConnectionStrings:Redis"] = RedisConnectionString,
            ["Cache:Provider"] = "Redis",
            ["Jwt:Key"] = JwtKey,
            ["Jwt:Issuer"] = "asisya-pruebas",
            ["Jwt:Audience"] = "asisya-pruebas",
            ["Database:MigrateOnStartup"] = "true",
            ["Seed:AdminPassword"] = AdminPassword,
            ["Seed:EditorPassword"] = "Editor123!",
            ["Seed:ReaderPassword"] = "Lector123!",
            ["Seed:ServicePassword"] = "Servicio123!",
            ["RateLimiting:Login:PermitLimit"] = "1000",
            ["RateLimiting:Bulk:PermitLimit"] = "1000",
            ["BulkJobs:WorkerEnabled"] = "false",
            ["BulkJobs:PollIntervalSeconds"] = "0.2",
            ["BulkJobs:LeaseSeconds"] = "30",
            ["Diagnostics:InstanceHeader"] = "true"
        };

        foreach (var (key, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[key] = value;
        }

        return new ApiFactory(settings, environment);
    }

    /// <summary>Deja la base sin datos de catálogo (conserva cuentas y proveedores) y vacía la caché.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);

        var cache = Api.Services.GetRequiredService<ICatalogCache>();
        foreach (var region in CacheRegions.All)
        {
            await cache.InvalidateAsync(region, CancellationToken.None);
        }
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async Task<int> ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class StackGroup : ICollectionFixture<StackFixture>
{
    public const string Name = "stack";
}

/// <summary>Una instancia de la API en memoria con la configuración indicada.</summary>
public sealed class ApiFactory(IReadOnlyDictionary<string, string?> settings, string environment) : WebApplicationFactory<Program>
{
    /// <summary>Cabecera con la que una prueba simula la dirección IP del cliente.</summary>
    public const string ClientIpHeader = "X-Test-Client-Ip";

    /// <summary>Emite un token firmado con la clave de las pruebas, sin pasar por el inicio de sesión.</summary>
    public string TokenFor(string role, string? username = null)
    {
        var user = UserAccount.Create(Guid.NewGuid(), username ?? $"prueba-{role}", "sin-uso", role, DateTime.UtcNow);
        return Services.GetRequiredService<IJwtTokenGenerator>().Create(user).AccessToken;
    }

    public HttpClient ClientFor(string? role, string? username = null)
    {
        var client = CreateClient();
        if (role is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor(role, username));
        }

        return client;
    }

    public HttpClient Admin() => ClientFor(Roles.Admin);

    public HttpClient Anonymous() => ClientFor(null);

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // La configuración del host llega a la aplicación antes de que Program.cs registre los servicios.
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(settings));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ClientIpStartupFilter>());
    }

    /// <summary>El servidor de pruebas no tiene dirección de cliente: se toma de una cabecera para probar los límites por IP.</summary>
    private sealed class ClientIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (HttpContext context, RequestDelegate nextMiddleware) =>
            {
                if (IPAddress.TryParse(context.Request.Headers[ClientIpHeader], out var address))
                {
                    context.Connection.RemoteIpAddress = address;
                }

                await nextMiddleware(context);
            });
            next(app);
        };
    }
}
