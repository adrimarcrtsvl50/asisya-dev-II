using Asisya.Application.Catalog;
using Asisya.Application.Dtos;
using Asisya.Domain.Entities;

namespace Asisya.Application.Mapping;

public static class CategoryMapper
{
    public static CategoryDto ToResponse(Category category) =>
        new(
            category.Id,
            category.Name,
            category.Description,
            category.Picture.Length > 0,
            category.PictureContentType,
            category.CreatedAt,
            category.Picture.Length > 0 ? Convert.ToBase64String(category.Picture) : null);
}
