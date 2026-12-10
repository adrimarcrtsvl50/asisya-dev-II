using Asisya.Application.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Asisya.Api.Http;

/// <summary>
/// La API escribe sus enlaces (la cabecera <c>Location</c> y la ruta de las fotos) desde su raíz. Cuando la
/// solicitud llega bajo un prefijo —la SPA la publica en <c>/api</c>— se antepone a esos enlaces, para que
/// el cliente pueda seguirlos tal como los recibe.
/// </summary>
public sealed class PathBaseLinksFilter : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var pathBase = context.HttpContext.Request.PathBase;
        if (!pathBase.HasValue || context.Result is not ObjectResult result)
        {
            return;
        }

        switch (result)
        {
            case CreatedResult created:
                created.Location = Rebase(created.Location, pathBase);
                break;
            case AcceptedResult accepted:
                accepted.Location = Rebase(accepted.Location, pathBase);
                break;
        }

        result.Value = result.Value switch
        {
            CategoryDto category => Rebase(category, pathBase),
            IEnumerable<CategoryDto> categories => categories.Select(category => Rebase(category, pathBase)).ToList(),
            ProductDetailDto product => product with { CategoryPictureUrl = Rebase(product.CategoryPictureUrl, pathBase) },
            var other => other
        };
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
        // No hay nada que hacer después de escribir la respuesta.
    }

    private static CategoryDto Rebase(CategoryDto category, PathString pathBase) =>
        category with { PictureUrl = Rebase(category.PictureUrl, pathBase) };

    /// <summary>Solo se tocan las rutas que parten de la raíz de la API; una URL absoluta se deja como está.</summary>
    private static string Rebase(string? link, PathString pathBase) =>
        link is not null && link.StartsWith('/') ? $"{pathBase}{link}" : link ?? string.Empty;
}
