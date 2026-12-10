using Asisya.Api.Extensions;
using Asisya.Application;
using Asisya.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddApiObservability();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiPlatform();
builder.Services.AddApiSecurity();
builder.Services.AddApiRateLimiting();
builder.Services.AddApiHealthChecks();
builder.Services.AddApiDocumentation();

var app = builder.Build();

// Paso de migración del despliegue: prepara la base y termina, sin levantar el servidor.
if (args.Contains(PipelineExtensions.MigrateOnlyArgument, StringComparer.OrdinalIgnoreCase))
{
    await app.MigrateAndSeedAsync();
    return;
}

await app.MigrateOnStartupIfConfiguredAsync();

app.UseApiPipeline();
app.MapControllers();
app.MapApiHealthChecks();

await app.RunAsync();
