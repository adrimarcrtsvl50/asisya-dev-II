using Asisya.Domain.Exceptions;

namespace Asisya.Domain.Entities;

public sealed class Product
{
    public Guid Id { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public Guid SupplierId { get; set; }

    public Supplier Supplier { get; set; } = null!;

    public Guid CategoryId { get; set; }

    public Category Category { get; set; } = null!;

    public string QuantityPerUnit { get; set; } = string.Empty;

    public decimal UnitPrice { get; set; }

    public int UnitsInStock { get; set; }

    public int UnitsOnOrder { get; set; }

    public int ReorderLevel { get; set; }

    public bool Discontinued { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();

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
        Validate(productName, supplierId, categoryId, quantityPerUnit, unitPrice, unitsInStock, unitsOnOrder, reorderLevel);

        return new Product
        {
            Id = id,
            ProductName = productName.Trim(),
            SupplierId = supplierId,
            CategoryId = categoryId,
            QuantityPerUnit = quantityPerUnit.Trim(),
            UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero),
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
        UnitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        UnitsInStock = unitsInStock;
        UnitsOnOrder = unitsOnOrder;
        ReorderLevel = reorderLevel;
        Discontinued = discontinued;
    }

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
