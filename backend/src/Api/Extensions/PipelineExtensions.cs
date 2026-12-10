using Asisya.Api.Middleware;
using Asisya.Api.Options;
using Asisya.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Asisya.Api.Extensions;

public static class PipelineExtensions
{
    public const string MigrateOnlyArgument = "--migrate-only";

    /// <summary>Prefijo con el que la SPA publica la API en su mismo origen.</summary>
    public const string SpaPathBase = "/api";

    /// <summary>Aplica migraciones y semilla. Lo usa el paso de migración del despliegue y el arranque en desarrollo.</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        await using var scope = app.Services.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await initializer.MigrateAndSeedAsync(app.Lifetime.ApplicationStopping);
    }

    public static async Task MigrateOnStartupIfConfiguredAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
        {
            await app.MigrateAndSeedAsync();
        }
    }

    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetRequiredService<IOptions<ForwardedHeadersSettings>>().Value.Enabled)
        {
            app.UseForwardedHeaders();
        }

        // Las rutas del enunciado (/Category, /Product, /Products) valen también bajo /api: el prefijo se
        // quita antes de enrutar y queda disponible para devolver enlaces que el cliente pueda seguir.
        app.UsePathBase(SpaPathBase);

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<ResponseHeadersMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseMiddleware<RequestContentTypeMiddleware>();
        app.UseResponseCompression();

        if (app.Environment.IsDevelopment() || app.Services.GetRequiredService<IOptions<SwaggerSettings>>().Value.Enabled)
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        // El enrutamiento se declara aquí, después de quitar el prefijo: por defecto correría antes que él.
        app.UseRouting();
        app.UseCors(CorsSettings.PolicyName);

        // El limitador va después de la autenticación para poder contar por usuario.
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        return app;
    }

    public static WebApplication MapApiHealthChecks(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = WriteAsync })
            .AllowAnonymous();

        var ready = new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(PlatformExtensions.ReadyTag),
            ResponseWriter = WriteAsync
        };
        app.MapHealthChecks("/health/ready", ready).AllowAnonymous();
        app.MapHealthChecks("/health", ready).AllowAnonymous();
        return app;
    }

    private static Task WriteAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description
            })
        });
}
