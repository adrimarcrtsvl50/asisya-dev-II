using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Abstractions.Security;
using Asisya.Infrastructure.Caching;
using Asisya.Infrastructure.Jobs;
using Asisya.Infrastructure.Persistence;
using Asisya.Infrastructure.Persistence.Repositories;
using Asisya.Application.Interfaces;
using Asisya.Infrastructure.Security;
using Asisya.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Asisya.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Falta la cadena ConnectionStrings:Default.");

        services.AddDbContext<AsisyaDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AsisyaDbContext).Assembly.GetName().Name)));

        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ISupplierRepository, SupplierRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(options => options.Key.Length >= 32, "Jwt:Key debe tener al menos 32 caracteres.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer), "Jwt:Issuer es obligatorio.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Audience), "Jwt:Audience es obligatorio.")
            .ValidateOnStart();
        services.AddSingleton<JwtTokenService>();
        services.AddSingleton<IJwtTokenGenerator>(provider => provider.GetRequiredService<JwtTokenService>());
        services.AddSingleton<IJwtTokenService>(provider => provider.GetRequiredService<JwtTokenService>());
        services.AddMemoryCache();
        services.AddSingleton<ICategoryCache, MemoryCategoryCache>();
        services.AddSingleton<ICatalogCache, MemoryCatalogCache>();
        services.AddSingleton<IBulkJobStore, InMemoryBulkJobStore>();
        services.AddSingleton<ChannelBulkJobQueue>();
        services.AddSingleton<IBulkJobQueue>(provider => provider.GetRequiredService<ChannelBulkJobQueue>());
        services.AddSingleton<IBulkJobReader>(provider => provider.GetRequiredService<ChannelBulkJobQueue>());
        services.AddHostedService<DatabaseStartup>();
        services.AddHostedService<BulkJobWorker>();
        return services;
    }
}
