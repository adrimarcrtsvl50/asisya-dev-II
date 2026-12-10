using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders");
        builder.HasKey(order => order.OrderId);
        builder.Property(order => order.OrderId).HasColumnName("order_id");
        builder.Property(order => order.CustomerId).HasColumnName("customer_id");
        builder.Property(order => order.EmployeeId).HasColumnName("employee_id");
        builder.Property(order => order.OrderDate).HasColumnName("order_date");
        builder.Property(order => order.RequiredDate).HasColumnName("required_date");
        builder.Property(order => order.ShippedDate).HasColumnName("shipped_date");
        builder.Property(order => order.ShipVia).HasColumnName("ship_via");
        builder.Property(order => order.Freight).HasColumnName("freight").HasPrecision(18, 2);
        builder.Property(order => order.ShipName).HasColumnName("ship_name").HasMaxLength(160);
        builder.Property(order => order.ShipAddress).HasColumnName("ship_address").HasMaxLength(200);
        builder.Property(order => order.ShipCity).HasColumnName("ship_city").HasMaxLength(80);
        builder.Property(order => order.ShipRegion).HasColumnName("ship_region").HasMaxLength(80);
        builder.Property(order => order.ShipPostalCode).HasColumnName("ship_postal_code").HasMaxLength(20);
        builder.Property(order => order.ShipCountry).HasColumnName("ship_country").HasMaxLength(80);

        builder.HasIndex(order => order.CustomerId);
        builder.HasIndex(order => order.EmployeeId);
        builder.HasIndex(order => order.ShipVia);

        builder.HasOne(order => order.Customer)
            .WithMany(customer => customer.Orders)
            .HasForeignKey(order => order.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(order => order.Employee)
            .WithMany(employee => employee.Orders)
            .HasForeignKey(order => order.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(order => order.Shipper)
            .WithMany(shipper => shipper.Orders)
            .HasForeignKey(order => order.ShipVia)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
