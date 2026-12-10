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
    public uint Version { get; private set; }

    public ICollection<OrderDetail> OrderDetails { get; } = new List<OrderDetail>();

    public static Product Create(
        Guid id,
        string productName,
        Guid supplierId,
        Guid categoryId,
        string quantityPerUnit,
        decimal unitPrice,
        int unitsInStock,
        int unitsOnOrder,
        int reorderLevel,
        bool discontinued,
        DateTime createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("El identificador del producto es obligatorio.");
        }

        Validate(productName, supplierId, categoryId, quantityPerUnit, unitPrice, unitsInStock, unitsOnOrder, reorderLevel);

        return new Product
        {
            Id = id,
            ProductName = productName.Trim(),
            SupplierId = supplierId,
            CategoryId = categoryId,
            QuantityPerUnit = quantityPerUnit.Trim(),
            UnitPrice = RoundPrice(unitPrice),
            UnitsInStock = unitsInStock,
            UnitsOnOrder = unitsOnOrder,
            ReorderLevel = reorderLevel,
            Discontinued = discontinued,
            CreatedAt = createdAt
        };
    }

    public void Update(
        string productName,
        Guid supplierId,
        Guid categoryId,
        string quantityPerUnit,
        decimal unitPrice,
        int unitsInStock,
        int unitsOnOrder,
        int reorderLevel,
        bool discontinued)
    {
        Validate(productName, supplierId, categoryId, quantityPerUnit, unitPrice, unitsInStock, unitsOnOrder, reorderLevel);

        ProductName = productName.Trim();
        SupplierId = supplierId;
        CategoryId = categoryId;
        QuantityPerUnit = quantityPerUnit.Trim();
        UnitPrice = RoundPrice(unitPrice);
        UnitsInStock = unitsInStock;
        UnitsOnOrder = unitsOnOrder;
        ReorderLevel = reorderLevel;
        Discontinued = discontinued;
    }

    private static decimal RoundPrice(decimal unitPrice) =>
        decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);

    private static void Validate(
        string productName,
        Guid supplierId,
        Guid categoryId,
        string quantityPerUnit,
        decimal unitPrice,
        int unitsInStock,
        int unitsOnOrder,
        int reorderLevel)
    {
        if (string.IsNullOrWhiteSpace(productName))
        {
            throw new DomainException("El nombre del producto es obligatorio.");
        }

        if (productName.Trim().Length > ProductNameMaxLength)
        {
            throw new DomainException($"El nombre del producto admite hasta {ProductNameMaxLength} caracteres.");
        }

        if (supplierId == Guid.Empty)
        {
            throw new DomainException("El proveedor es obligatorio.");
        }

        if (categoryId == Guid.Empty)
        {
            throw new DomainException("La categoría es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(quantityPerUnit))
        {
            throw new DomainException("La cantidad por unidad es obligatoria.");
        }

        if (quantityPerUnit.Trim().Length > QuantityPerUnitMaxLength)
        {
            throw new DomainException($"La cantidad por unidad admite hasta {QuantityPerUnitMaxLength} caracteres.");
        }

        if (unitPrice < 0)
        {
            throw new DomainException("El precio no puede ser negativo.");
        }

        if (unitsInStock < 0 || unitsOnOrder < 0 || reorderLevel < 0)
        {
            throw new DomainException("El stock, los pedidos y el punto de reorden no pueden ser negativos.");
        }
    }
}
