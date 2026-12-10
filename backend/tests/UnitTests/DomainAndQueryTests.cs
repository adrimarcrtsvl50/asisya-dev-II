using Asisya.Application.Catalog;
using Asisya.Application.Common;
using Asisya.Application.Dtos;
using Asisya.Application.Validation;
using Asisya.Domain.Entities;
using Asisya.Domain.Exceptions;

namespace Asisya.UnitTests;

public sealed class DomainAndQueryTests
{
    [Fact]
    public void Product_create_rejects_negative_price()
    {
        var error = Assert.Throws<DomainException>(() =>
            Product.Create(Guid.NewGuid(), "Servidor", Guid.NewGuid(), Guid.NewGuid(), "1U", -1, 1, 0, 1, false, DateTime.UtcNow));

        Assert.Equal("El precio no puede ser negativo.", error.Message);
    }

    [Fact]
    public void Product_query_uses_product_name_as_search_and_clamps_the_page()
    {
        var query = new ProductQuery { Page = 0, PageSize = 500, ProductName = "  rack  " };

        query.Normalize();

        Assert.Equal(1, query.Page);
        Assert.Equal(100, query.PageSize);
        Assert.Equal("rack", query.Search);
    }

    [Fact]
    public async Task Bulk_validator_rejects_quantity_above_the_limit()
    {
        var validator = new BulkCreateRequestValidator();

        var result = await validator.ValidateAsync(new BulkGenerateProductsRequestDto
        {
            Count = CatalogRules.MaxBulkQuantity + 1,
            Mode = "sync"
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Random_products_keep_category_supplier_and_distinct_names()
    {
        var picture = CategoryPictures.For("CLOUD");
        var category = Category.Create(Guid.NewGuid(), "CLOUD", "nube", picture.Bytes, picture.ContentType, DateTime.UtcNow);
        var supplier = new Supplier { Id = Guid.NewGuid(), CompanyName = "Nube Andina" };

        var first = RandomProductFactory.Create(category, supplier, 1);
        var second = RandomProductFactory.Create(category, supplier, 2);

        Assert.Equal(category.Id, first.CategoryId);
        Assert.Equal(supplier.Id, first.SupplierId);
        Assert.NotEqual(first.ProductName, second.ProductName);
        Assert.Equal("1 instancia / hora", first.QuantityPerUnit);
    }

    [Fact]
    public void Intake_prefers_the_nested_product_over_flat_fields()
    {
        var nested = new CreateProductRequestDto
        {
            ProductName = "Rack anidado",
            SupplierId = Guid.NewGuid(),
            CategoryId = Guid.NewGuid(),
            UnitPrice = 20
        };
        var request = new ProductIntakeRequest
        {
            ProductName = "Plano",
            Product = nested
        };

        Assert.Equal("Rack anidado", request.ToCreate().ProductName);
        Assert.False(request.IsRandomBulk);
    }

    [Fact]
    public void Default_picture_depends_on_the_category_name()
    {
        var servers = CategoryPictures.For("servidores");
        var cloud = CategoryPictures.For("CLOUD");
        var other = CategoryPictures.For("Redes");

        Assert.Equal("image/svg+xml", servers.ContentType);
        Assert.NotEmpty(servers.Bytes);
        Assert.Contains("SERVIDORES", System.Text.Encoding.UTF8.GetString(servers.Bytes));
        Assert.Contains("CLOUD", System.Text.Encoding.UTF8.GetString(cloud.Bytes));
        Assert.Contains("CATEGORIA", System.Text.Encoding.UTF8.GetString(other.Bytes));
    }
}
