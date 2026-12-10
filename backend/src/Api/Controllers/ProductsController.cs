using Asisya.Api.Http;
using Asisya.Api.Security;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asisya.Api.Controllers;

[ApiController]
[Route("Products")]
[Authorize(Policy = Policies.CatalogRead)]
public sealed class ProductsController(ProductService products) : ControllerBase
{
    /// <summary>Lista productos con paginación, filtros, búsqueda y orden.</summary>
    /// <remarks>Los parámetros no válidos (orden desconocido, rangos invertidos, tamaño fuera de 1–100) responden 400.</remarks>
    [HttpGet]
    [ProducesResponseType<PagedResultDto<ProductListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypes.ProblemJson)]
    public async Task<ActionResult<PagedResultDto<ProductListItemDto>>> List([FromQuery] ProductQuery query, CancellationToken cancellationToken) =>
        Ok(await products.SearchAsync(query, cancellationToken));

    /// <summary>Devuelve el detalle de un producto con la foto de su categoría.</summary>
    /// <remarks>La respuesta lleva <c>ETag</c>. Con <c>If-None-Match</c> y la misma versión responde 304.</remarks>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypes.ProblemJson)]
    public async Task<ActionResult<ProductDetailDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var product = await products.GetAsync(id, cancellationToken);
        var entityTag = EntityTags.ForVersion(product.Version);

        Response.Headers.ETag = entityTag;
        Response.Headers.CacheControl = "private, no-cache";

        return EntityTags.Matches(Request.Headers.IfNoneMatch, entityTag)
            ? StatusCode(StatusCodes.Status304NotModified)
            : Ok(product);
    }

    /// <summary>Crea un producto.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.CatalogWrite)]
    [ProducesResponseType<ProductDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypes.ProblemJson)]
    public async Task<ActionResult<ProductDetailDto>> Create([FromBody] CreateProductRequestDto request, CancellationToken cancellationToken)
    {
        var created = await products.CreateAsync(request, cancellationToken);
        Response.Headers.ETag = EntityTags.ForVersion(created.Version);
        return Created($"/Products/{created.ProductId}", created);
    }

    /// <summary>Actualiza un producto.</summary>
    /// <remarks>
    /// <c>If-Match</c> es opcional: si se envía con el <c>ETag</c> leído y el producto cambió desde entonces, responde 412.
    /// </remarks>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.CatalogWrite)]
    [ProducesResponseType<ProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypes.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypes.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, MediaTypes.ProblemJson)]
    public async Task<ActionResult<ProductDetailDto>> Update(Guid id, [FromBody] UpdateProductRequestDto request, CancellationToken cancellationToken)
    {
        var expectedVersions = EntityTags.ParseVersions(Request.Headers.IfMatch);
        var updated = await products.UpdateAsync(id, request, expectedVersions, cancellationToken);
        Response.Headers.ETag = EntityTags.ForVersion(updated.Version);
        return Ok(updated);
    }

    /// <summary>Borra un producto.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.CatalogWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypes.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypes.ProblemJson)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await products.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
