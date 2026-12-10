using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

public sealed class OrderDetailConfiguration : IEntityTypeConfiguration<OrderDetail>
{
    public void Configure(EntityTypeBuilder<OrderDetail> builder)
    {
        builder.ToTable("order_details");
        builder.HasKey(detail => new { detail.OrderId, detail.ProductId });
        builder.Property(detail => detail.OrderId).HasColumnName("order_id");
        builder.Property(detail => detail.ProductId).HasColumnName("product_id");
        builder.Property(detail => detail.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,2)").HasPrecision(18, 2).IsRequired();
        builder.Property(detail => detail.Quantity).HasColumnName("quantity");
        builder.Property(detail => detail.Discount).HasColumnName("discount").HasPrecision(4, 3);

        builder.HasOne(detail => detail.Order)
            .WithMany(order => order.OrderDetails)
            .HasForeignKey(detail => detail.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(detail => detail.Product)
            .WithMany(product => product.OrderDetails)
            .HasForeignKey(detail => detail.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
