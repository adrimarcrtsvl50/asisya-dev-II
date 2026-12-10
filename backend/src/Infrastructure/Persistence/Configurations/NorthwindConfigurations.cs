using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

// Resto del diagrama de la prueba: clientes, empleados, transportistas, pedidos y su detalle.
// Los índices no asociados a claves foráneas son los que el diagrama marca (I1, I2…).

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(customer => customer.CustomerId);
        builder.Property(customer => customer.CustomerId).HasColumnName("customer_id");
        builder.Property(customer => customer.CompanyName).HasColumnName("company_name").HasMaxLength(160).IsRequired();
        builder.Property(customer => customer.ContactName).HasColumnName("contact_name").HasMaxLength(120);
        builder.Property(customer => customer.ContactTitle).HasColumnName("contact_title").HasMaxLength(80);
        builder.Property(customer => customer.Address).HasColumnName("address").HasMaxLength(200);
        builder.Property(customer => customer.City).HasColumnName("city").HasMaxLength(80);
        builder.Property(customer => customer.Region).HasColumnName("region").HasMaxLength(80);
        builder.Property(customer => customer.PostalCode).HasColumnName("postal_code").HasMaxLength(20);
        builder.Property(customer => customer.Country).HasColumnName("country").HasMaxLength(80);
        builder.Property(customer => customer.Phone).HasColumnName("phone").HasMaxLength(40);
        builder.Property(customer => customer.Fax).HasColumnName("fax").HasMaxLength(40);

        builder.HasIndex(customer => customer.City).HasDatabaseName("ix_customers_city");
        builder.HasIndex(customer => customer.CompanyName).HasDatabaseName("ix_customers_company_name");
        builder.HasIndex(customer => customer.PostalCode).HasDatabaseName("ix_customers_postal_code");
        builder.HasIndex(customer => customer.Region).HasDatabaseName("ix_customers_region");
    }
}

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("employees");
        builder.HasKey(employee => employee.EmployeeId);
        builder.Property(employee => employee.EmployeeId).HasColumnName("employee_id");
        builder.Property(employee => employee.LastName).HasColumnName("last_name").HasMaxLength(80).IsRequired();
        builder.Property(employee => employee.FirstName).HasColumnName("first_name").HasMaxLength(80).IsRequired();
        builder.Property(employee => employee.Title).HasColumnName("title").HasMaxLength(80);
        builder.Property(employee => employee.TitleOfCourtesy).HasColumnName("title_of_courtesy").HasMaxLength(25);
        builder.Property(employee => employee.BirthDate).HasColumnName("birth_date");
        builder.Property(employee => employee.HireDate).HasColumnName("hire_date");
        builder.Property(employee => employee.Address).HasColumnName("address").HasMaxLength(200);
        builder.Property(employee => employee.City).HasColumnName("city").HasMaxLength(80);
        builder.Property(employee => employee.Region).HasColumnName("region").HasMaxLength(80);
        builder.Property(employee => employee.PostalCode).HasColumnName("postal_code").HasMaxLength(20);
        builder.Property(employee => employee.Country).HasColumnName("country").HasMaxLength(80);
        builder.Property(employee => employee.HomePhone).HasColumnName("home_phone").HasMaxLength(40);
        builder.Property(employee => employee.Extension).HasColumnName("extension").HasMaxLength(10);
        builder.Property(employee => employee.Photo).HasColumnName("photo").HasColumnType("bytea");
        builder.Property(employee => employee.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.Property(employee => employee.ReportsTo).HasColumnName("reports_to");

        builder.HasIndex(employee => employee.LastName).HasDatabaseName("ix_employees_last_name");
        builder.HasIndex(employee => employee.PostalCode).HasDatabaseName("ix_employees_postal_code");

        builder.HasOne(employee => employee.Manager)
            .WithMany(employee => employee.DirectReports)
            .HasForeignKey(employee => employee.ReportsTo)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ShipperConfiguration : IEntityTypeConfiguration<Shipper>
{
    public void Configure(EntityTypeBuilder<Shipper> builder)
    {
        builder.ToTable("shippers");
        builder.HasKey(shipper => shipper.ShipperId);
        builder.Property(shipper => shipper.ShipperId).HasColumnName("shipper_id");
        builder.Property(shipper => shipper.CompanyName).HasColumnName("company_name").HasMaxLength(160).IsRequired();
        builder.Property(shipper => shipper.Phone).HasColumnName("phone").HasMaxLength(40);
    }
}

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
        builder.HasIndex(order => order.OrderDate).HasDatabaseName("ix_orders_order_date");
        builder.HasIndex(order => order.ShippedDate).HasDatabaseName("ix_orders_shipped_date");
        builder.HasIndex(order => order.ShipPostalCode).HasDatabaseName("ix_orders_ship_postal_code");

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
