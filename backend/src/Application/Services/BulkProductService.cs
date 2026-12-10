using System.Diagnostics;
using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;
using Asisya.Domain.Exceptions;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace Asisya.Application.Services;

public sealed class BulkProductService : IRandomProductGenerator
{
    private readonly ICategoryRepository _categories;
    private readonly ISupplierRepository _suppliers;
    private readonly IProductRepository _products;
    private readonly ICatalogCache _cache;
    private readonly IValidator<BulkGenerateProductsRequestDto> _validator;
    private readonly IValidator<CreateProductRequestDto> _itemValidator;
    private readonly IBulkJobStore _jobs;
    private readonly IBulkJobQueue _queue;
    private readonly ILogger<BulkProductService> _logger;

    public BulkProductService(
        ICategoryRepository categories,
        ISupplierRepository suppliers,
        IProductRepository products,
        ICatalogCache cache,
        IValidator<BulkGenerateProductsRequestDto> validator,
        IValidator<CreateProductRequestDto> itemValidator,
        IBulkJobStore jobs,
        IBulkJobQueue queue,
        ILogger<BulkProductService> logger)
    {
        _categories = categories;
        _suppliers = suppliers;
        _products = products;
        _cache = cache;
        _validator = validator;
        _itemValidator = itemValidator;
        _jobs = jobs;
        _queue = queue;
        _logger = logger;
    }

    public async Task<BulkGenerateProductsResponseDto> CreateRandomAsync(BulkGenerateProductsRequestDto request, CancellationToken cancellationToken)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationFailedException(validation);
        }

        if (request.Mode.Equals("async", StringComparison.OrdinalIgnoreCase))
        {
            var job = _jobs.Create(request.ResolvedCount, request.CategoryNames);
            await _queue.EnqueueAsync(job.Id, cancellationToken);
            return new BulkGenerateProductsResponseDto(
                "Queued", 0, 0, "in-memory-channel", job.Id, request.ResolvedCount, 0);
        }

        var result = await ExecuteAsync(request.ResolvedCount, request.CategoryNames, cancellationToken);
        return new BulkGenerateProductsResponseDto(
            "Completed", result.Created, result.ElapsedMilliseconds, result.Strategy, null, request.ResolvedCount, result.Created);
    }

    public async Task<BulkGenerateProductsResponseDto> CreateManyAsync(
        IReadOnlyList<CreateProductRequestDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count is < 1 or > CatalogRules.MaxBulkQuantity)
        {
            throw new DomainException($"El lote debe tener entre 1 y {CatalogRules.MaxBulkQuantity} productos.");
        }

        foreach (var item in items)
        {
            var validation = await _itemValidator.ValidateAsync(item, cancellationToken);
            if (!validation.IsValid)
            {
                throw new ValidationFailedException(validation);
            }
        }

        foreach (var categoryId in items.Select(item => item.CategoryId).Distinct())
        {
            if (!await _categories.ExistsAsync(categoryId, cancellationToken))
            {
                throw new NotFoundException("La categoría no existe.");
            }
        }

        foreach (var supplierId in items.Select(item => item.SupplierId).Distinct())
        {
            if (!await _suppliers.ExistsAsync(supplierId, cancellationToken))
            {
                throw new NotFoundException("El proveedor no existe.");
            }
        }

        var watch = Stopwatch.StartNew();
        var created = await InsertBatchesAsync(items.Select(ToExplicitProduct).ToList(), cancellationToken);
        watch.Stop();
        return new BulkGenerateProductsResponseDto(
            "Completed", created, watch.ElapsedMilliseconds, "postgresql-binary-copy", null, items.Count, created);
    }

    public Task<BulkExecutionResult> ExecuteAsync(
        int quantity,
        IReadOnlyList<string>? categoryNames,
        CancellationToken cancellationToken) =>
        ExecuteCoreAsync(quantity, categoryNames, cancellationToken);

    private async Task<BulkExecutionResult> ExecuteCoreAsync(
        int quantity,
        IReadOnlyList<string>? categoryNames,
        CancellationToken cancellationToken)
    {
        var categories = await ResolveCategoriesAsync(categoryNames, cancellationToken);
        var suppliers = await _suppliers.ListAsync(cancellationToken);
        if (suppliers.Count == 0)
        {
            throw new DomainException("No hay proveedores registrados para asociar los productos.");
        }

        var buffer = new List<Product>(CatalogRules.BulkBatchSize);
        var created = 0;
        var watch = Stopwatch.StartNew();

        for (var index = 0; index < quantity; index++)
        {
            buffer.Add(RandomProductFactory.Create(
                categories[index % categories.Count],
                suppliers[index % suppliers.Count],
                index));

            if (buffer.Count == CatalogRules.BulkBatchSize)
            {
                created += await InsertBatchesAsync(buffer, cancellationToken);
                buffer.Clear();
            }
        }

        if (buffer.Count > 0)
        {
            created += await InsertBatchesAsync(buffer, cancellationToken);
        }

        watch.Stop();
        _logger.LogInformation(
            "Carga masiva completada: {Created} productos en {Elapsed} ms con COPY binario.",
            created,
            watch.ElapsedMilliseconds);

        return new BulkExecutionResult(created, watch.ElapsedMilliseconds, "postgresql-binary-copy");
    }

    public BulkJobState GetJob(Guid id) =>
        _jobs.Get(id) ?? throw new NotFoundException("El trabajo de carga no existe.");

    private async Task<int> InsertBatchesAsync(List<Product> products, CancellationToken cancellationToken)
    {
        var created = 0;
        for (var offset = 0; offset < products.Count; offset += CatalogRules.BulkBatchSize)
        {
            var count = Math.Min(CatalogRules.BulkBatchSize, products.Count - offset);
            created += await _products.BulkInsertAsync(products.GetRange(offset, count), cancellationToken);
        }

        _cache.InvalidateProducts();
        _logger.LogInformation("Se insertaron {Created} productos con COPY binario.", created);
        return created;
    }

    private static Product ToExplicitProduct(CreateProductRequestDto item) =>
        Product.Create(
            Guid.NewGuid(),
            item.ProductName,
            item.SupplierId,
            item.CategoryId,
            string.IsNullOrWhiteSpace(item.QuantityPerUnit) ? "1 unidad" : item.QuantityPerUnit,
            item.UnitPrice,
            item.UnitsInStock,
            item.UnitsOnOrder,
            item.ReorderLevel,
            item.Discontinued,
            DateTime.UtcNow);

    private async Task<IReadOnlyList<Category>> ResolveCategoriesAsync(
        IReadOnlyList<string>? categoryNames,
        CancellationToken cancellationToken)
    {
        var requiredNames = categoryNames is { Count: > 0 }
            ? categoryNames.Select(name => name.Trim()).Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : CatalogRules.BulkCategories;
        var categories = await _categories.GetByNamesAsync(requiredNames, cancellationToken);
        var missing = requiredNames
            .Where(required => categories.All(category => !category.Name.Equals(required, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        if (missing.Length > 0)
        {
            throw new DomainException(
                $"Crea primero las categorías {string.Join(" y ", missing)}.");
        }

        return requiredNames
            .Select(required => categories.First(category => category.Name.Equals(required, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
