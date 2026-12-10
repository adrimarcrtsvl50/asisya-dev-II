using System.IO.Compression;
using System.Reflection;
using Asisya.Api.ErrorHandling;
using Asisya.Api.Health;
using Asisya.Api.Http;
using Asisya.Api.Middleware;
using Asisya.Api.Options;
using Asp.Versioning;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi;

namespace Asisya.Api.Extensions;

public static class PlatformExtensions
{
    public const string ReadyTag = "ready";

    /// <summary>Cabecera con la que el cliente elige la versión de la API. Si falta, se usa la 1.0.</summary>
    public const string ApiVersionHeader = "X-Api-Version";

    private static readonly string[] ExposedHeaders =
        ["ETag", "Location", "Retry-After", CorrelationIdMiddleware.HeaderName, "api-supported-versions"];

    /// <summary>Controladores, formato de errores, versión de la API, compresión, CORS y cabeceras reenviadas.</summary>
    public static IServiceCollection AddApiPlatform(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiProblemDetails.Customize);
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services
            .AddControllers(options =>
            {
                // La validación vive en FluentValidation; se evita un segundo juego de mensajes automáticos.
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                InvalidModelStateResponse.Localize(options.ModelBindingMessageProvider);
                options.Filters.Add<PathBaseLinksFilter>();

                // La API solo habla JSON: ni text/plain ni text/json, tampoco en la documentación.
                options.OutputFormatters.RemoveType<StringOutputFormatter>();
                foreach (var formatter in options.OutputFormatters.OfType<SystemTextJsonOutputFormatter>())
                {
                    formatter.SupportedMediaTypes.Remove("text/json");
                }

                foreach (var formatter in options.InputFormatters.OfType<SystemTextJsonInputFormatter>())
                {
                    formatter.SupportedMediaTypes.Remove("text/json");
                    formatter.SupportedMediaTypes.Remove("application/*+json");
                }
            })
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);

        // Versión por cabecera: las rutas del enunciado (/Category, /Product, /Products) no cambian.
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
                options.ApiVersionReader = new HeaderApiVersionReader(ApiVersionHeader);
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                // Agrupa las operaciones como «v1» y documenta la cabecera de versión como opcional.
                options.GroupNameFormat = "'v'VVV";
                options.AssumeDefaultVersionWhenUnspecified = true;
            });

        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Append("application/problem+json");
        });

        // Con el nivel más rápido Brotli comprime peor que gzip; con este la respuesta sale más pequeña
        // y es el formato que eligen los navegadores cuando aceptan ambos.
        services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);

        services.AddOptions<DiagnosticsSettings>().BindConfiguration(DiagnosticsSettings.SectionName);
        services.AddOptions<SwaggerSettings>().BindConfiguration(SwaggerSettings.SectionName);
        services.AddOptions<ForwardedHeadersSettings>().BindConfiguration(ForwardedHeadersSettings.SectionName);

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IConfiguration>((cors, configuration) =>
        {
            var settings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();
            cors.AddPolicy(CorsSettings.PolicyName, policy => policy
                .WithOrigins([.. settings.Origins])
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders(ExposedHeaders));
        });

        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((forwarded, configuration) =>
        {
            var settings = configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>()
                ?? new ForwardedHeadersSettings();

            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            forwarded.ForwardLimit = Math.Max(1, settings.ForwardLimit);
            foreach (var network in settings.KnownNetworks)
            {
                forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });

        return services;
    }

    /// <summary><c>/health/live</c> no comprueba dependencias; <c>/health/ready</c> comprueba la base y la caché.</summary>
    public static IServiceCollection AddApiHealthChecks(this IServiceCollection services)
    {
        services.AddSingleton<SchemaState>();
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag])
            .AddCheck<CacheHealthCheck>("cache", failureStatus: HealthStatus.Degraded, tags: [ReadyTag]);

        return services;
    }

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Asisya Catálogo API",
                Version = "v1",
                Description = "Productos y categorías. Inicia sesión en POST /Auth/login y usa el token como Bearer."
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Token de POST /Auth/login. Escribe solo el token; Swagger añade el prefijo Bearer."
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });

            foreach (var assembly in new[] { Assembly.GetExecutingAssembly(), typeof(Application.DependencyInjection).Assembly })
            {
                var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
                if (File.Exists(xmlPath))
                {
                    options.IncludeXmlComments(xmlPath);
                }
            }
        });

        return services;
    }
}
