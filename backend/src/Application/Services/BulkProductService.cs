using System.Diagnostics;
using Asisya.Application.Abstractions.Caching;
using Asisya.Application.Abstractions.Jobs;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.Domain.Exceptions;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace Asisya.Application.Services;

/// <summary>Reglas con las que se toman y reintentan los trabajos de carga en segundo plano.</summary>
public sealed record BulkJobPolicy(TimeSpan Lease, int MaxAttempts);

/// <summary>
/// Carga masiva de productos: generación aleatoria (síncrona o como trabajo en segundo plano)
/// e inserción de lotes explícitos. Toda carga es atómica.
/// </summary>
public sealed class BulkProductService(
    ICategoryRepository categories,
    ISupplierRepository suppliers,
    IProductBulkWriter writer,
    IBulkJobRepository jobs,
    IUnitOfWork unitOfWork,
    IBulkJobSignal signal,
    ICatalogCache cache,
    IValidator<GenerateProductsRequestDto> generateValidator,
    IValidator<CreateProductsBatchRequestDto> batchValidator,
    BulkJobPolicy policy,
    TimeProvider clock,
    ILogger<BulkProductService> logger) : IBulkJobProcessor
{
    public async Task<BulkOperationResponseDto> GenerateAsync(
        GenerateProductsRequestDto request,
        string requestedBy,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await generateValidator.EnsureValidAsync(request, cancellationToken);

        // Se comprueba antes de encolar: si faltan las categorías, el cliente lo sabe en el acto.
        var targets = await ResolveTargetsAsync(request.Categories, cancellationToken);

        if (string.Equals(request.Mode, BulkModes.Async, StringComparison.OrdinalIgnoreCase))
        {
            var job = BulkJob.Queue(Guid.NewGuid(), request.Count, request.Categories, requestedBy, Now);
            await jobs.AddAsync(job, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            signal.Notify();
            return new BulkOperationResponseDto(BulkStatuses.Queued, request.Count, 0, 0, CatalogRules.CopyStrategy, job.Id);
        }

        var watch = Stopwatch.StartNew();
        var inserted = await writer.WriteAsync(
            RandomProductFactory.Generate(request.Count, targets.Categories, targets.SupplierIds, Now),
            cancellationToken);
        watch.Stop();

        await PublishAsync(inserted, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Carga masiva: {Inserted} productos en {Elapsed} ms.", inserted, watch.ElapsedMilliseconds);
        }

        return new BulkOperationResponseDto(
            BulkStatuses.Completed, request.Count, inserted, watch.ElapsedMilliseconds, CatalogRules.CopyStrategy, null);
    }

    public async Task<BulkOperationResponseDto> CreateBatchAsync(
        CreateProductsBatchRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await batchValidator.EnsureValidAsync(request, cancellationToken);
        await EnsureReferencesExistAsync(request.Items, cancellationToken);

        var createdAt = Now;
        var watch = Stopwatch.StartNew();
        var inserted = await writer.WriteAsync(
            request.Items.Select(item => ProductMapper.ToEntity(item, Guid.NewGuid(), createdAt)),
            cancellationToken);
        watch.Stop();

        await PublishAsync(inserted, cancellationToken);
        return new BulkOperationResponseDto(
            BulkStatuses.Completed, request.Items.Count, inserted, watch.ElapsedMilliseconds, CatalogRules.CopyStrategy, null);
    }

    public async Task<BulkJobDto> GetJobAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await jobs.FindAsync(id, cancellationToken)
            ?? throw new NotFoundException("El trabajo de carga no existe.");
        return BulkJobMapper.ToDto(job);
    }

    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        var job = await jobs.TryClaimNextAsync(policy.Lease, policy.MaxAttempts, cancellationToken);
        if (job is null)
        {
            return false;
        }

        // Un trabajo que llega ya cargado perdió a su titular entre guardar las filas y cerrarlo:
        // no se repite la carga, solo se termina de cerrar.
        var loaded = job.Status == BulkJobStatus.Loaded
            ? new BulkJobWriteResult(true, job.InsertedCount, job.ElapsedMilliseconds)
            : await LoadAsync(job, cancellationToken);

        if (loaded is { Committed: true })
        {
            await CloseAsync(job, loaded, cancellationToken);
        }

        return true;
    }

    /// <summary>Genera e inserta los productos del trabajo. Devuelve <c>null</c> si la carga no llegó a guardarse.</summary>
    private async Task<BulkJobWriteResult?> LoadAsync(BulkJob job, CancellationToken cancellationToken)
    {
        var leaseToken = job.LeaseToken
            ?? throw new InvalidOperationException("El trabajo tomado no tiene titular.");

        try
        {
            var targets = await ResolveTargetsAsync(job.CategoryNames, cancellationToken);
            var result = await writer.WriteForJobAsync(
                job.Id,
                leaseToken,
                RandomProductFactory.Generate(job.RequestedCount, targets.Categories, targets.SupplierIds, Now),
                cancellationToken);

            if (!result.Committed)
            {
                logger.LogWarning("Trabajo {JobId}: otra instancia lo tomó; esta carga se descartó.", job.Id);
            }

            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // La instancia se está apagando: el trabajo vuelve a la cola sin gastar el intento.
            await jobs.ReleaseAsync(job.Id, leaseToken, refundAttempt: true, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "El trabajo {JobId} falló en el intento {Attempt}.", job.Id, job.Attempts);

            // Un error de negocio no se arregla reintentando; uno inesperado se reintenta hasta agotar los intentos.
            if (exception is DomainException || job.Attempts >= policy.MaxAttempts)
            {
                await jobs.MarkFailedAsync(job.Id, leaseToken, Truncate(exception.Message), CancellationToken.None);
            }
            else
            {
                await jobs.ReleaseAsync(job.Id, leaseToken, refundAttempt: false, CancellationToken.None);
            }

            return null;
        }
    }

    /// <summary>
    /// Cierra un trabajo cuyas filas ya están guardadas. El orden importa: primero se invalida la caché y
    /// solo después el trabajo figura como completado, de modo que quien lo ve terminado ya lee los datos
    /// nuevos en cualquier réplica. Son pasos breves que no se interrumpen aunque la instancia se esté
    /// apagando; si aun así no llegan a ejecutarse, otra instancia los repite al vencer el arrendamiento.
    /// </summary>
    private async Task CloseAsync(BulkJob job, BulkJobWriteResult loaded, CancellationToken cancellationToken)
    {
        await PublishAsync(loaded.Inserted, cancellationToken);
        await jobs.MarkCompletedAsync(job.Id, CancellationToken.None);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Trabajo {JobId}: {Inserted} productos en {Elapsed} ms.", job.Id, loaded.Inserted, loaded.ElapsedMilliseconds);
        }
    }

    /// <summary>
    /// Hace visible una carga ya confirmada: invalida la caché de productos y, después, pone al día la tabla.
    /// La invalidación va primero para que ninguna réplica siga sirviendo páginas anteriores mientras dura
    /// el mantenimiento.
    /// </summary>
    private async Task PublishAsync(int inserted, CancellationToken cancellationToken)
    {
        await cache.InvalidateAsync(CacheRegions.Products, CancellationToken.None);
        await writer.RefreshStatisticsAsync(inserted, cancellationToken);
    }

    private DateTime Now => clock.GetStorableUtcNow();

    private static string Truncate(string message) =>
        message.Length <= BulkJob.ErrorMaxLength ? message : message[..BulkJob.ErrorMaxLength];

    private async Task<(IReadOnlyList<CategorySummary> Categories, IReadOnlyList<Guid> SupplierIds)> ResolveTargetsAsync(
        IReadOnlyCollection<string>? requestedNames,
        CancellationToken cancellationToken)
    {
        var names = requestedNames is { Count: > 0 }
            ? requestedNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray()
            : [.. CatalogRules.DefaultBulkCategories];

        var byName = new Dictionary<string, CategorySummary>(StringComparer.OrdinalIgnoreCase);
        foreach (var category in await categories.GetByNamesAsync(names, cancellationToken))
        {
            byName.TryAdd(category.Name, category);
        }

        var missing = names.Where(name => !byName.ContainsKey(name)).ToArray();
        if (missing.Length > 0)
        {
            var missingNames = string.Join(" y ", missing);
            throw new DomainException(missing.Length == 1
                ? $"No es posible generar los productos porque aún no existe la categoría {missingNames}. Créala antes de continuar."
                : $"No es posible generar los productos porque aún no existen las categorías {missingNames}. Créalas antes de continuar.");
        }

        var supplierIds = await suppliers.ListIdsAsync(cancellationToken);
        if (supplierIds.Count == 0)
        {
            throw new DomainException("No hay proveedores registrados para asociar los productos.");
        }

        return (names.Select(name => byName[name]).ToList(), supplierIds);
    }

    private async Task EnsureReferencesExistAsync(
        IReadOnlyList<CreateProductRequestDto> items,
        CancellationToken cancellationToken)
    {
        foreach (var categoryId in items.Select(item => item.CategoryId).Distinct())
        {
            if (!await categories.ExistsAsync(categoryId, cancellationToken))
            {
                throw new ValidationFailedException("items.categoryId", $"La categoría {categoryId} no existe.");
            }
        }

        foreach (var supplierId in items.Select(item => item.SupplierId).Distinct())
        {
            if (!await suppliers.ExistsAsync(supplierId, cancellationToken))
            {
                throw new ValidationFailedException("items.supplierId", $"El proveedor {supplierId} no existe.");
            }
        }
    }
}
