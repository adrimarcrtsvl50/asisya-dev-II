namespace Asisya.Application.Dtos;

public sealed record BulkGenerateProductsResponseDto(
    string Status,
    int Created,
    long ElapsedMilliseconds,
    string Strategy,
    Guid? JobId,
    int RequestedCount = 0,
    int InsertedCount = 0);

public sealed class BulkJobState
{
    public Guid Id { get; init; }

    public int Quantity { get; init; }

    public IReadOnlyList<string> CategoryNames { get; init; } = [];

    public string Status { get; set; } = "Queued";

    public int Created { get; set; }

    public long ElapsedMilliseconds { get; set; }

    public string? Error { get; set; }

    public DateTime CreatedAt { get; init; }
}
