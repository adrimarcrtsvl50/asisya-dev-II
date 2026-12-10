using System.Reflection;
using System.Runtime.CompilerServices;
using Asisya.Api.Controllers;
using Asisya.Application.Services;
using Asisya.Domain.Entities;
using Asisya.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;

namespace Asisya.UnitTests.Api;

/// <summary>
/// Reglas de arquitectura comprobadas por reflexión: quién puede depender de quién, qué puede salir por la API
/// y cómo se protegen las entidades. Si alguien rompe una regla, falla una prueba.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Product).Assembly;
    private static readonly Assembly Application = typeof(ProductService).Assembly;
    private static readonly Assembly Infrastructure = typeof(AsisyaDbContext).Assembly;
    private static readonly Assembly Api = typeof(ProductsController).Assembly;

    private static string[] References(Assembly assembly) =>
        [.. assembly.GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty)];

    [Fact]
    public void Domain_depends_only_on_the_base_class_library() =>
        // «netstandard» aparece cuando la medición de cobertura instrumenta el ensamblado; también es la biblioteca base.
        References(Domain).Should().OnlyContain(name =>
            name.StartsWith("System", StringComparison.Ordinal) || name == "netstandard");

    [Fact]
    public void Application_knows_the_domain_but_not_the_infrastructure_or_the_web()
    {
        var references = References(Application);

        references.Should().Contain("Asisya.Domain");
        references.Should().NotContain(name =>
            name.StartsWith("Asisya.Infrastructure", StringComparison.Ordinal)
            || name.StartsWith("Asisya.Api", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            || name.StartsWith("Npgsql", StringComparison.Ordinal)
            || name.StartsWith("StackExchange", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Infrastructure_implements_the_application_without_knowing_the_api()
    {
        var references = References(Infrastructure);

        references.Should().Contain("Asisya.Application");
        references.Should().NotContain(name =>
            name.StartsWith("Asisya.Api", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.AspNetCore.Mvc", StringComparison.Ordinal));
    }

    [Fact]
    public void Controllers_never_expose_domain_entities()
    {
        var exposed = Api.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(controller => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(action => action.GetParameters().Select(parameter => parameter.ParameterType).Append(action.ReturnType))
            .SelectMany(Flatten)
            .Where(type => type.Assembly == Domain)
            .Select(type => type.FullName)
            .Distinct();

        exposed.Should().BeEmpty("la API habla en DTO, no en entidades");
    }

    [Fact]
    public void There_is_a_controller_for_each_resource()
    {
        var controllers = Api.GetTypes().Where(type => typeof(ControllerBase).IsAssignableFrom(type)).Select(type => type.Name);

        controllers.Should().BeEquivalentTo(
            nameof(AuthController),
            nameof(CategoriesController),
            nameof(ProductsController),
            nameof(ProductGenerationController),
            nameof(SuppliersController));
    }

    [Fact]
    public void Entities_cannot_be_modified_from_outside()
    {
        var mutable = Domain.GetTypes()
            .Where(type => type.Namespace == typeof(Product).Namespace && type.IsClass)
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(property => property.SetMethod is { IsPublic: true } setter && !IsInitOnly(setter))
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}");

        mutable.Should().BeEmpty("el estado de una entidad solo cambia por sus fábricas y métodos");
    }

    [Fact]
    public void Every_port_has_an_adapter()
    {
        var ports = Application.GetTypes()
            .Where(type => type.IsInterface && type.Namespace is not null && type.Namespace.Contains(".Abstractions.", StringComparison.Ordinal));
        var implementations = Infrastructure.GetTypes().Concat(Application.GetTypes()).Where(type => type is { IsClass: true, IsAbstract: false }).ToList();

        var orphans = ports
            .Where(port => !implementations.Exists(port.IsAssignableFrom))
            .Select(port => port.Name);

        orphans.Should().BeEmpty();
    }

    private static IEnumerable<Type> Flatten(Type type)
    {
        yield return type;

        if (type.HasElementType)
        {
            foreach (var inner in Flatten(type.GetElementType()!))
            {
                yield return inner;
            }
        }

        foreach (var argument in type.GetGenericArguments().SelectMany(Flatten))
        {
            yield return argument;
        }
    }

    private static bool IsInitOnly(MethodInfo setter) =>
        setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));
}
