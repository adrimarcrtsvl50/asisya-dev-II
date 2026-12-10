using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asisya.Api.Controllers;

[ApiController]
[Authorize]
[Route("Supplier")]
[Route("api/Supplier")]
public sealed class SuppliersController : ControllerBase
{
    private readonly SupplierService _suppliers;

    public SuppliersController(SupplierService suppliers)
    {
        _suppliers = suppliers;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SupplierResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupplierResponse>>> List(CancellationToken cancellationToken)
    {
        var suppliers = await _suppliers.ListAsync(cancellationToken);
        return Ok(suppliers);
    }
}
