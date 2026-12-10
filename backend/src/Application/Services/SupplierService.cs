using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;

namespace Asisya.Application.Services;

public sealed class SupplierService(ISupplierRepository suppliers)
{
    public async Task<IReadOnlyList<SupplierDto>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await suppliers.ListAsync(cancellationToken);
        return items.Select(SupplierMapper.ToDto).ToList();
    }
}
