namespace Asisya.Application.Dtos;

public sealed record CreateCategoryRequestDto
{
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? PictureBase64 { get; init; }

    public string? PictureContentType { get; init; }
}
