namespace Asisya.Application.Common;

public sealed class ProductQuery
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public string? Search { get; set; }

    public Guid? CategoryId { get; set; }

    public string? CategoryName { get; set; }

    public string? ProductName { get; set; }

    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    public int? MinStock { get; set; }

    public int? MaxStock { get; set; }

    public bool? Discontinued { get; set; }

    public string SortBy { get; set; } = "createdAt";

    public bool Descending { get; set; } = true;

    public ProductQuery Normalize()
    {
        if (Page < 1)
        {
            Page = 1;
        }

        PageSize = PageSize switch
        {
            < 1 => 20,
            > 100 => 100,
            _ => PageSize
        };

        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        ProductName = string.IsNullOrWhiteSpace(ProductName) ? null : ProductName.Trim();
        if (Search is null && ProductName is not null)
        {
            Search = ProductName;
        }

        CategoryName = string.IsNullOrWhiteSpace(CategoryName) ? null : CategoryName.Trim();
        SortBy = string.IsNullOrWhiteSpace(SortBy) ? "createdAt" : SortBy.Trim();
        return this;
    }
}
