using Asisya.Application.Catalog;
using Asisya.Application.Mapping;
using FluentAssertions;

namespace Asisya.UnitTests.Mappings;

public sealed class ProductMapperTests
{
    [Fact]
    public void ToDetail_includes_the_category_picture_as_base64()
    {
        var picture = new byte[] { 137, 80, 78, 71 };
        var product = Sample(picture, "image/png");

        var dto = ProductMapper.ToDetail(product);

        dto.ProductName.Should().Be("ProLiant DL380");
        dto.CategoryName.Should().Be("SERVIDORES");
        dto.CategoryPictureBase64.Should().Be(Convert.ToBase64String(picture));
        dto.CategoryPicture.Should().Be($"data:image/png;base64,{Convert.ToBase64String(picture)}");
    }

    [Fact]
    public void ToDetail_leaves_the_picture_empty_when_the_category_has_none()
    {
        var dto = ProductMapper.ToDetail(Sample([], "image/png"));

        dto.CategoryPictureBase64.Should().BeNull();
        dto.CategoryPicture.Should().BeEmpty();
    }

    [Fact]
    public void ToResponse_maps_the_list_without_the_category_picture()
    {
        var dto = ProductMapper.ToResponse(Sample(new byte[] { 1, 2, 3 }, "image/png"));

        dto.ProductName.Should().Be("ProLiant DL380");
        dto.UnitPrice.Should().Be(3450.00m);
        dto.UnitsInStock.Should().Be(25);
        dto.CategoryName.Should().Be("SERVIDORES");
    }

    private static ProductReadModel Sample(byte[] picture, string contentType) => new()
    {
        Id = Guid.NewGuid(),
        ProductName = "ProLiant DL380",
        SupplierId = Guid.NewGuid(),
        SupplierName = "Andes Rack",
        CategoryId = Guid.NewGuid(),
        CategoryName = "SERVIDORES",
        CategoryDescription = "Servidores rack y torre",
        CategoryPicture = picture,
        CategoryPictureContentType = contentType,
        QuantityPerUnit = "1U rack",
        UnitPrice = 3450.00m,
        UnitsInStock = 25,
        UnitsOnOrder = 2,
        ReorderLevel = 5,
        Discontinued = false,
        CreatedAt = DateTime.UtcNow
    };
}
