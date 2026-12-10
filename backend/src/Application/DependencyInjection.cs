using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Asisya.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductService>();
        services.AddScoped<SupplierService>();
        services.AddScoped<BulkProductService>();
        services.AddScoped<IRandomProductGenerator>(provider => provider.GetRequiredService<BulkProductService>());
        services.AddScoped<AuthService>();
        return services;
    }
}
