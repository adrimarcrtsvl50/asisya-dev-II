using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using Asisya.Domain.Exceptions;
using FluentValidation;

namespace Asisya.Application.Services;

public sealed class ProductService
{
    private static readonly TimeSpan ListTtl = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DetailTtl = TimeSpan.FromMinutes(5);

    private readonly IProductRepository _products;
    private readonly ICategoryRepository _categories;
    private readonly ISupplierRepository _suppliers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICatalogCache _cache;
    private readonly IValidator<CreateProductRequestDto> _createValidator;
    private readonly IValidator<UpdateProductRequestDto> _updateValidator;

    public ProductService(
        IProductRepository products,
        ICategoryRepository categories,
        ISupplierRepository suppliers,
        IUnitOfWork unitOfWork,
        ICatalogCache cache,
        IValidator<CreateProductRequestDto> createValidator,
        IValidator<UpdateProductRequestDto> updateValidator)
    {
        _products = products;
        _categories = categories;
        _suppliers = suppliers;
        _unitOfWork = unitOfWork;
        _cache = cache;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public Task<PagedResultDto<ProductListItemDto>> SearchAsync(ProductQuery query, CancellationToken cancellationToken)
    {
        var normalized = query.Normalize();
        var key = string.Join(':',
            "products",
            _cache.ProductVersion,
            normalized.Page,
            normalized.PageSize,
            normalized.Search,
            normalized.CategoryId,
            normalized.CategoryName,
            normalized.MinPrice,
            normalized.MaxPrice,
            normalized.MinStock,
            normalized.MaxStock,
            normalized.Discontinued,
            normalized.SortBy,
            normalized.Descending);

        return _cache.GetOrCreateAsync(key, ListTtl, async ct =>
        {
            var (items, total) = await _products.SearchAsync(normalized, ct);
            return new PagedResultDto<ProductListItemDto>
            {
                Items = items.Select(ProductMapper.ToResponse).ToList(),
                Page = normalized.Page,
                PageSize = normalized.PageSize,
                TotalCount = total
            };
        }, cancellationToken);
    }

    public Task<ProductDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var key = $"product:{_cache.ProductVersion}:{id}";
        return _cache.GetOrCreateAsync(key, DetailTtl, async ct =>
        {
            var product = await _products.GetByIdAsync(id, ct)
                ?? throw new NotFoundException("El producto no existe.");
            return ProductMapper.ToDetail(product);
        }, cancellationToken);
    }

    public async Task<ProductDetailDto> CreateAsync(CreateProductRequestDto request, CancellationToken cancellationToken)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationFailedException(validation);
        }

        await EnsureReferencesAsync(request.CategoryId, request.SupplierId, cancellationToken);
        var product = Build(Guid.NewGuid(), request.ProductName, request.SupplierId, request.CategoryId, request.QuantityPerUnit, request.UnitPrice, request.UnitsInStock, request.UnitsOnOrder, request.ReorderLevel, request.Discontinued);
        await _products.AddAsync(product, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _cache.InvalidateProducts();
        return await GetAsync(product.Id, cancellationToken);
    }

    public async Task<ProductDetailDto> UpdateAsync(Guid id, UpdateProductRequestDto request, CancellationToken cancellationToken)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationFailedException(validation);
        }

        var product = await _products.GetTrackedByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("El producto no existe.");

        await EnsureReferencesAsync(request.CategoryId, request.SupplierId, cancellationToken);
        product.Update(
            request.ProductName,
            request.SupplierId,
            request.CategoryId,
            string.IsNullOrWhiteSpace(request.QuantityPerUnit) ? "1 unidad" : request.QuantityPerUnit,
            request.UnitPrice,
            request.UnitsInStock,
            request.UnitsOnOrder,
            request.ReorderLevel,
            request.Discontinued);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _cache.InvalidateProducts();
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await _products.GetTrackedByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("El producto no existe.");
        _products.Remove(product);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _cache.InvalidateProducts();
    }

    private async Task EnsureReferencesAsync(Guid categoryId, Guid supplierId, CancellationToken cancellationToken)
    {
        if (!await _categories.ExistsAsync(categoryId, cancellationToken))
        {
            throw new NotFoundException("La categoría no existe.");
        }

        if (!await _suppliers.ExistsAsync(supplierId, cancellationToken))
        {
            throw new NotFoundException("El proveedor no existe.");
        }
    }

    private static Domain.Entities.Product Build(
        Guid id,
        string productName,
        Guid supplierId,
        Guid categoryId,
        string? quantityPerUnit,
        decimal unitPrice,
        int unitsInStock,
        int unitsOnOrder,
        int reorderLevel,
        bool discontinued) =>
        Domain.Entities.Product.Create(
            id,
            productName,
            supplierId,
            categoryId,
            string.IsNullOrWhiteSpace(quantityPerUnit) ? "1 unidad" : quantityPerUnit,
            unitPrice,
            unitsInStock,
            unitsOnOrder,
            reorderLevel,
            discontinued,
            DateTime.UtcNow);
}
