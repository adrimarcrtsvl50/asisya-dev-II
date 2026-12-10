using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using Asisya.Api.Options;
using Asisya.Api.Security;
using Asisya.Domain.Security;
using Asisya.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Asisya.Api.Extensions;

public static class SecurityExtensions
{
    private const string UnknownClient = "desconocido";

    /// <summary>Autenticación JWT y políticas de autorización por rol.</summary>
    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Los parámetros de validación se arman al resolver las opciones, con la misma clave que firma los tokens.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var settings = jwt.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)),
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtTokenService.NameClaim,
                    RoleClaimType = JwtTokenService.RoleClaim
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.CatalogRead, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(Policies.CatalogWrite, policy => policy.RequireRole(Roles.Admin, Roles.Editor))
            .AddPolicy(Policies.CatalogBulk, policy => policy.RequireRole(Roles.Admin, Roles.Service));

        return services;
    }

    /// <summary>
    /// Límites de frecuencia con una partición por cliente: el inicio de sesión se cuenta por dirección IP
    /// y las cargas masivas por usuario. Un cliente que agota su cupo no afecta a los demás.
    /// </summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingSettings>().BindConfiguration(RateLimitingSettings.SectionName);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, _) =>
            {
                var httpContext = context.HttpContext;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    httpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(
                    new ProblemDetailsContext
                    {
                        HttpContext = httpContext,
                        ProblemDetails = new ProblemDetails { Status = StatusCodes.Status429TooManyRequests }
                    });
            };

            options.AddPolicy(RateLimitPolicies.Login, httpContext =>
                Partition(ClientAddress(httpContext), Settings(httpContext).Login));

            options.AddPolicy(RateLimitPolicies.Bulk, httpContext =>
                Partition(httpContext.User.Identity?.Name ?? ClientAddress(httpContext), Settings(httpContext).Bulk));
        });

        return services;
    }

    private static RateLimitingSettings Settings(HttpContext httpContext) =>
        httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingSettings>>().Value;

    private static string ClientAddress(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? UnknownClient;

    private static RateLimitPartition<string> Partition(string key, RateLimitWindow window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, window.PermitLimit),
            Window = TimeSpan.FromSeconds(Math.Max(1, window.WindowSeconds)),
            QueueLimit = 0
        });
}
