using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id).HasColumnName("id");
        builder.Property(product => product.ProductName).HasColumnName("product_name").HasMaxLength(200).IsRequired();
        builder.Property(product => product.SupplierId).HasColumnName("supplier_id");
        builder.Property(product => product.CategoryId).HasColumnName("category_id");
        builder.Property(product => product.QuantityPerUnit).HasColumnName("quantity_per_unit").HasMaxLength(100).IsRequired();
        builder.Property(product => product.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,2)").HasPrecision(18, 2).IsRequired();
        builder.Property(product => product.UnitsInStock).HasColumnName("units_in_stock").IsRequired();
        builder.Property(product => product.UnitsOnOrder).HasColumnName("units_on_order").IsRequired();
        builder.Property(product => product.ReorderLevel).HasColumnName("reorder_level").IsRequired();
        builder.Property(product => product.Discontinued).HasColumnName("discontinued").IsRequired();
        builder.Property(product => product.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(product => product.CategoryId);
        builder.HasIndex(product => product.SupplierId);
        builder.HasIndex(product => product.ProductName);
        builder.HasIndex(product => product.UnitPrice);
        builder.HasIndex(product => product.Discontinued);
        builder.HasIndex(product => product.UnitsInStock).HasDatabaseName("ix_products_units_in_stock");
        builder.HasIndex(product => new { product.CategoryId, product.Discontinued, product.UnitPrice })
            .HasDatabaseName("ix_products_category_discontinued_price");

        builder.HasOne(product => product.Category)
            .WithMany(category => category.Products)
            .HasForeignKey(product => product.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(product => product.Supplier)
            .WithMany(supplier => supplier.Products)
            .HasForeignKey(product => product.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
