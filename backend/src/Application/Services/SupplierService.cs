using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;

namespace Asisya.Application.Services;

public sealed class SupplierService
{
    private readonly ISupplierRepository _suppliers;

    public SupplierService(ISupplierRepository suppliers)
    {
        _suppliers = suppliers;
    }

    public async Task<IReadOnlyList<SupplierResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var suppliers = await _suppliers.ListAsync(cancellationToken);
        return suppliers.Select(SupplierMapper.ToResponse).ToList();
    }
}
