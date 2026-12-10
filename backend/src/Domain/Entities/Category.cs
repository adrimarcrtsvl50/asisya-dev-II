using Asisya.Domain.Exceptions;

namespace Asisya.Domain.Entities;

public sealed class Category
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public byte[] Picture { get; set; } = [];

    public string PictureContentType { get; set; } = "image/svg+xml";

    public DateTime CreatedAt { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();

    public static Category Create(
        Guid id,
        string name,
        string description,
        byte[] picture,
        string pictureContentType,
        DateTime createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El identificador de la categoría es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("El nombre de la categoría es obligatorio.");
        }

        if (picture is null || picture.Length == 0)
        {
            throw new DomainException("La categoría debe tener una foto.");
        }

        if (string.IsNullOrWhiteSpace(pictureContentType))
        {
            throw new DomainException("El tipo de la foto es obligatorio.");
        }

        return new Category
        {
            Id = id,
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            Picture = picture,
            PictureContentType = pictureContentType.Trim(),
            CreatedAt = createdAt
        };
    }
}
