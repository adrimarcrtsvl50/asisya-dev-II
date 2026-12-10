namespace Asisya.Application.Dtos;

public static class BulkModes
{
    public const string Sync = "sync";

    public const string Async = "async";

    public static bool IsKnown(string? mode) =>
        string.Equals(mode, Sync, StringComparison.OrdinalIgnoreCase)
        || string.Equals(mode, Async, StringComparison.OrdinalIgnoreCase);
}

public static class BulkStatuses
{
    public const string Completed = "Completed";

    public const string Queued = "Queued";
}

/// <summary>Cuerpo de <c>POST /Product</c>: genera productos aleatorios y los reparte entre las categorías.</summary>
public sealed record GenerateProductsRequestDto
{
    /// <summary>Cantidad de productos a generar, entre 1 y 100.000.</summary>
    public int Count { get; init; }

    /// <summary>Nombres de las categorías destino. Por defecto, SERVIDORES y CLOUD.</summary>
    public IReadOnlyList<string>? Categories { get; init; }

    /// <summary><c>sync</c> espera el resultado (200); <c>async</c> encola un trabajo (202).</summary>
    public string Mode { get; init; } = BulkModes.Sync;
}

/// <summary>Cuerpo de <c>POST /Product/batch</c>: inserta en bloque los productos indicados.</summary>
public sealed record CreateProductsBatchRequestDto
{
    public IReadOnlyList<CreateProductRequestDto> Items { get; init; } = [];
}

public sealed record BulkOperationResponseDto(
    string Status,
    int RequestedCount,
    int InsertedCount,
    long ElapsedMilliseconds,
    string Strategy,
    Guid? JobId);

public sealed record BulkJobDto(
    Guid Id,
    string Status,
    int RequestedCount,
    int InsertedCount,
    long ElapsedMilliseconds,
    string? Error,
    IReadOnlyList<string> Categories,
    int Attempts,
    string RequestedBy,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? FinishedAt);
