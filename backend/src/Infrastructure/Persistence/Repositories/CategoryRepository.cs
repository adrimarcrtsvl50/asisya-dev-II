using System.Linq.Expressions;
using Asisya.Application.Abstractions.Persistence;
using Asisya.Application.Catalog;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class CategoryRepository(AsisyaDbContext db) : ICategoryRepository
{
    // Proyección sin la foto: los listados no traen el binario de la base.
    private static readonly Expression<Func<Category, CategorySummary>> ToSummary = category => new CategorySummary(
        category.Id,
        category.Name,
        category.Description,
        category.PictureContentType,
        category.Picture.Length > 0,
        category.CreatedAt);

    public async Task AddAsync(Category category, CancellationToken cancellationToken) =>
        await db.Categories.AddAsync(category, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        var pattern = LikePattern.Exact(name.Trim());
        return db.Categories.AnyAsync(category => EF.Functions.ILike(category.Name, pattern, LikePattern.EscapeCharacter), cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Categories.AnyAsync(category => category.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CategorySummary>> ListAsync(CancellationToken cancellationToken) =>
        await db.Categories
            .OrderBy(category => category.Name)
            .Select(ToSummary)
            .ToListAsync(cancellationToken);

    public Task<CategorySummary?> GetSummaryAsync(Guid id, CancellationToken cancellationToken) =>
        db.Categories
            .Where(category => category.Id == id)
            .Select(ToSummary)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<CategoryPicture?> GetPictureAsync(Guid id, CancellationToken cancellationToken) =>
        db.Categories
            .Where(category => category.Id == id)
            .Select(category => new CategoryPicture(category.Picture, category.PictureContentType))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<CategorySummary>> GetByNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken)
    {
        // Las categorías son pocas: se comparan en memoria sin distinguir mayúsculas.
        var wanted = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        var all = await ListAsync(cancellationToken);
        return all.Where(category => wanted.Contains(category.Name)).ToList();
    }
}
