using Asisya.Api.Security;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Asisya.Api.Controllers;

/// <summary>Cargas masivas de productos. Solo para administradores y procesos internos.</summary>
[ApiController]
[Route("Product")]
[Authorize(Policy = Policies.CatalogBulk)]
public sealed class ProductGenerationController(BulkProductService bulk) : ControllerBase
{
    private const int MaxBatchBodyBytes = 10 * 1024 * 1024;

    /// <summary>Genera productos aleatorios y los guarda en una sola operación atómica.</summary>
    /// <remarks>
    /// Con <c>mode: "sync"</c> responde 200 al terminar. Con <c>mode: "async"</c> responde 202 y el progreso
    /// se consulta en la dirección de la cabecera <c>Location</c>. Las categorías deben existir (POST /Category).
    /// </remarks>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Bulk)]
    [ProducesResponseType<BulkOperationResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<BulkOperationResponseDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypes.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, MediaTypes.ProblemJson)]
    public async Task<ActionResult<BulkOperationResponseDto>> Generate([FromBody] GenerateProductsRequestDto request, CancellationToken cancellationToken)
    {
        var result = await bulk.GenerateAsync(request, User.Identity?.Name ?? "desconocido", cancellationToken);
        return result.JobId is { } jobId
            ? Accepted($"/Product/jobs/{jobId}", result)
            : Ok(result);
    }

    /// <summary>Inserta en bloque los productos indicados (hasta 5.000 por solicitud).</summary>
    [HttpPost("batch")]
    [EnableRateLimiting(RateLimitPolicies.Bulk)]
    [RequestSizeLimit(MaxBatchBodyBytes)]
    [ProducesResponseType<BulkOperationResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypes.ProblemJson)]
    public async Task<ActionResult<BulkOperationResponseDto>> CreateBatch([FromBody] CreateProductsBatchRequestDto request, CancellationToken cancellationToken) =>
        Ok(await bulk.CreateBatchAsync(request, cancellationToken));

    /// <summary>Consulta el estado de una carga en segundo plano.</summary>
    [HttpGet("jobs/{id:guid}")]
    [ProducesResponseType<BulkJobDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypes.ProblemJson)]
    public async Task<ActionResult<BulkJobDto>> GetJob(Guid id, CancellationToken cancellationToken) =>
        Ok(await bulk.GetJobAsync(id, cancellationToken));
}
