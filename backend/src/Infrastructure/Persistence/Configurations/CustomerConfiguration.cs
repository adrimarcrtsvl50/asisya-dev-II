using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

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
    }
}
