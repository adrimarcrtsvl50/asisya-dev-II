namespace Asisya.Application.Dtos;

public sealed record CategoryDto(
    Guid Id,
    string Name,
    string Description,
    bool HasPicture,
    string PictureContentType,
    DateTime CreatedAt,
    string? PictureBase64 = null);
