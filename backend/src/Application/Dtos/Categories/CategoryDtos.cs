namespace Asisya.Application.Dtos;

public sealed record CategoryDto(
    Guid Id,
    string Name,
    string Description,
    bool HasPicture,
    string PictureContentType,
    string PictureUrl,
    DateTime CreatedAt);

public sealed record CreateCategoryRequestDto
{
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    /// <summary>Foto en base64 (PNG, JPEG, GIF, WebP o SVG, hasta 150 KB). Si falta, se asigna una por defecto.</summary>
    public string? PictureBase64 { get; init; }

    /// <summary>Tipo MIME de la foto. Obligatorio cuando se envía <see cref="PictureBase64"/>.</summary>
    public string? PictureContentType { get; init; }
}
