using Asisya.Api.Http;
using Asisya.Api.Security;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asisya.Api.Controllers;

[ApiController]
[Route("Category")]
[Authorize(Policy = Policies.CatalogRead)]
public sealed class CategoriesController(CategoryService categories) : ControllerBase
{
    // Un SVG puede traer scripts: estas directivas impiden que se ejecuten si alguien abre la foto directamente.
    private const string PictureContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

    /// <summary>Crea una categoría. Si no se envía foto, recibe una por defecto.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.CatalogWrite)]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypes.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypes.ProblemJson)]
    public async Task<ActionResult<CategoryDto>> Create([FromBody] CreateCategoryRequestDto request, CancellationToken cancellationToken)
    {
        var created = await categories.CreateAsync(request, cancellationToken);
        return Created($"/Category/{created.Id}", created);
    }

    /// <summary>Lista las categorías.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> List(CancellationToken cancellationToken) =>
        Ok(await categories.ListAsync(cancellationToken));

    /// <summary>Devuelve una categoría.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypes.ProblemJson)]
    public async Task<ActionResult<CategoryDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await categories.GetAsync(id, cancellationToken));

    /// <summary>Devuelve la foto de la categoría como binario, con <c>ETag</c> para revalidarla.</summary>
    [HttpGet("{id:guid}/picture")]
    [Produces("image/png", "image/jpeg", "image/gif", "image/webp", "image/svg+xml")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypes.ProblemJson)]
    public async Task<IActionResult> GetPicture(Guid id, CancellationToken cancellationToken)
    {
        var picture = await categories.GetPictureAsync(id, cancellationToken);
        var entityTag = EntityTags.ForContent(picture.Content);

        Response.Headers.ETag = entityTag;
        Response.Headers.CacheControl = "private, max-age=3600";
        Response.Headers.ContentSecurityPolicy = PictureContentSecurityPolicy;

        return EntityTags.Matches(Request.Headers.IfNoneMatch, entityTag)
            ? StatusCode(StatusCodes.Status304NotModified)
            : File(picture.Content, picture.ContentType);
    }
}
