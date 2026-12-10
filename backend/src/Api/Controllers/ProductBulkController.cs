using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Asisya.Api.Controllers;

[ApiController]
[Authorize]
[Route("Product")]
[Route("api/Product")]
public sealed class ProductBulkController : ControllerBase
{
    private readonly BulkProductService _bulk;
    private readonly ProductService _products;

    public ProductBulkController(BulkProductService bulk, ProductService products)
    {
        _bulk = bulk;
        _products = products;
    }

    [HttpPost]
    [EnableRateLimiting("bulk")]
    [ProducesResponseType(typeof(BulkGenerateProductsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(BulkGenerateProductsResponseDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] ProductIntakeRequest request, CancellationToken cancellationToken)
    {
        if (request.IsRandomBulk)
        {
            var result = await _bulk.CreateRandomAsync(request.ToBulk(), cancellationToken);
            if (result.JobId is Guid jobId)
            {
                return Accepted($"/Product/jobs/{jobId}", result);
            }

            return Ok(result);
        }

        if (request.IsItemBatch)
        {
            var result = await _bulk.CreateManyAsync(request.Items!, cancellationToken);
            return Ok(result);
        }

        var created = await _products.CreateAsync(request.ToCreate(), cancellationToken);
        return Created($"/Products/{created.ProductId}", created);
    }

    [HttpGet("jobs/{id:guid}")]
    [ProducesResponseType(typeof(BulkJobState), StatusCodes.Status200OK)]
    public ActionResult<BulkJobState> GetJob(Guid id)
    {
        var job = _bulk.GetJob(id);
        return Ok(job);
    }
}
