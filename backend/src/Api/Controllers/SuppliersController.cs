using Asisya.Api.Security;
using Asisya.Application.Dtos;
using Asisya.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asisya.Api.Controllers;

[ApiController]
[Route("Supplier")]
[Authorize(Policy = Policies.CatalogRead)]
public sealed class SuppliersController(SupplierService suppliers) : ControllerBase
{
    /// <summary>Lista los proveedores disponibles para asociar a un producto.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SupplierDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupplierDto>>> List(CancellationToken cancellationToken) =>
        Ok(await suppliers.ListAsync(cancellationToken));
}
