namespace Asisya.Application.Catalog;

/// <summary>Datos de una categoría sin la foto, para listados y validaciones.</summary>
public sealed record CategorySummary(
    Guid Id,
    string Name,
    string Description,
    string PictureContentType,
    bool HasPicture,
    DateTime CreatedAt);

public sealed record CategoryPicture(byte[] Content, string ContentType);
