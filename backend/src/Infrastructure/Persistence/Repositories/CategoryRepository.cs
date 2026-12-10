using Asisya.Application.Abstractions.Persistence;
using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asisya.Infrastructure.Persistence.Repositories;

public sealed class CategoryRepository : ICategoryRepository
{
    private readonly AsisyaDbContext _db;

    public CategoryRepository(AsisyaDbContext db)
    {
        _db = db;
    }

    public Task AddAsync(Category category, CancellationToken cancellationToken) =>
        _db.Categories.AddAsync(category, cancellationToken).AsTask();

    public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken) =>
        _db.Categories.AnyAsync(category => category.Name.ToUpper() == name.ToUpper(), cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Categories.AnyAsync(category => category.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken) =>
        await _db.Categories.AsNoTracking().OrderBy(category => category.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Category>> GetByNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken)
    {
        var normalized = names.Select(name => name.ToUpperInvariant()).ToArray();
        return await _db.Categories
            .AsNoTracking()
            .Where(category => normalized.Contains(category.Name.ToUpper()))
            .ToListAsync(cancellationToken);
    }
}
