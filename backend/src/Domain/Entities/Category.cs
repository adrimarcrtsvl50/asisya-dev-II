using Asisya.Domain.Exceptions;

namespace Asisya.Domain.Entities;

public sealed class Category
{
    public const int NameMaxLength = 100;

    public const int DescriptionMaxLength = 500;

    public const int PictureContentTypeMaxLength = 80;

    private Category()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public byte[] Picture { get; private set; } = [];

    public string PictureContentType { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public ICollection<Product> Products { get; } = new List<Product>();

    public static Category Create(
        Guid id,
        string name,
        string? description,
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

        if (name.Trim().Length > NameMaxLength)
        {
            throw new DomainException($"El nombre de la categoría admite hasta {NameMaxLength} caracteres.");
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
