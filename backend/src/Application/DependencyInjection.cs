using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Asisya.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Todos los validadores llevan su mensaje en español; no dependen de la cultura del servidor.
        ValidatorOptions.Global.LanguageManager.Enabled = false;

        services.TryAddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<AuthService>();
        services.AddScoped<CategoryPictureReader>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductReferences>();
        services.AddScoped<ProductValidators>();
        services.AddScoped<ProductService>();
        services.AddScoped<SupplierService>();
        services.AddScoped<BulkProductService>();
        services.AddScoped<IBulkJobProcessor>(provider => provider.GetRequiredService<BulkProductService>());
        return services;
    }
}
