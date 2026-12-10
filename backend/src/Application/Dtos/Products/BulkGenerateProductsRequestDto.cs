namespace Asisya.Application.Dtos;

public sealed record BulkGenerateProductsRequestDto
{
    public int? Count { get; init; }

    public int? Quantity { get; init; }

    public int? BulkCount { get; init; }

    public int? GenerateRandomCount { get; init; }

    public IReadOnlyList<string>? CategoryNames { get; init; }

    public string Mode { get; init; } = "sync";

    public int ResolvedCount => GenerateRandomCount ?? BulkCount ?? Count ?? Quantity ?? 0;
}
