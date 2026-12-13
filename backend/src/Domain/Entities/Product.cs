using Asisya.Domain.Exceptions;

namespace Asisya.Domain.Entities;

public sealed class Product
{
    public const int ProductNameMaxLength = 200;

    public const int QuantityPerUnitMaxLength = 100;

    private Product()
    {
    }

    public Guid Id { get; private set; }

    public string ProductName { get; private set; } = string.Empty;

    public Guid SupplierId { get; private set; }

    public Supplier Supplier { get; private set; } = null!;

    public Guid CategoryId { get; private set; }

    public Category Category { get; private set; } = null!;

    public string QuantityPerUnit { get; private set; } = string.Empty;

    public decimal UnitPrice { get; private set; }

    public int UnitsInStock { get; private set; }

    public int UnitsOnOrder { get; private set; }

    public int ReorderLevel { get; private set; }

    public bool Discontinued { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>Versión de la fila (columna de sistema <c>xmin</c>). Cambia con cada escritura.</summary>
    public uint Version { get; }

    public ICollection<OrderDetail> OrderDetails { get; } = new List<OrderDetail>();

    public static Product Create(Guid id, ProductData data, DateTime createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El identificador del producto es obligatorio.");
        }

        var product = new Product { Id = id, CreatedAt = createdAt };
        product.Update(data);
        return product;
    }

    public void Update(ProductData data)
    {
        Validate(data);

        ProductName = data.ProductName.Trim();
        SupplierId = data.SupplierId;
        CategoryId = data.CategoryId;
        QuantityPerUnit = data.QuantityPerUnit.Trim();
        UnitPrice = decimal.Round(data.UnitPrice, 2, MidpointRounding.AwayFromZero);
        UnitsInStock = data.UnitsInStock;
        UnitsOnOrder = data.UnitsOnOrder;
        ReorderLevel = data.ReorderLevel;
        Discontinued = data.Discontinued;
    }

    private static void Validate(ProductData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (string.IsNullOrWhiteSpace(data.ProductName))
        {
            throw new DomainException("El nombre del producto es obligatorio.");
        }

        if (data.ProductName.Trim().Length > ProductNameMaxLength)
        {
            throw new DomainException($"El nombre del producto admite hasta {ProductNameMaxLength} caracteres.");
        }

        if (data.SupplierId == Guid.Empty)
        {
            throw new DomainException("El proveedor es obligatorio.");
        }

        if (data.CategoryId == Guid.Empty)
        {
            throw new DomainException("La categoría es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(data.QuantityPerUnit))
        {
            throw new DomainException("La cantidad por unidad es obligatoria.");
        }

        if (data.QuantityPerUnit.Trim().Length > QuantityPerUnitMaxLength)
        {
            throw new DomainException($"La cantidad por unidad admite hasta {QuantityPerUnitMaxLength} caracteres.");
        }

        if (data.QuantityPerUnit.TrimStart().StartsWith('-'))
        {
            throw new DomainException("La cantidad por unidad no puede ser negativa.");
        }

        if (data.UnitPrice < 0)
        {
            throw new DomainException("El precio no puede ser negativo.");
        }

        if (data.UnitsInStock < 0 || data.UnitsOnOrder < 0 || data.ReorderLevel < 0)
        {
            throw new DomainException("El stock, los pedidos y el punto de reorden no pueden ser negativos.");
        }
    }
}
