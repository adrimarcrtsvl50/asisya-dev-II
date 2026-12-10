using System.Text;
using Asisya.Api.Extensions;
using Asisya.Application;
using Asisya.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// HTTP permite bytes ISO-8859-1 en los valores de las cabeceras. Se aceptan como tales en lugar de
// rechazar la solicitud antes de que la aplicación pueda responder con su formato de error.
builder.WebHost.ConfigureKestrel(kestrel => kestrel.RequestHeaderEncodingSelector = _ => Encoding.Latin1);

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
