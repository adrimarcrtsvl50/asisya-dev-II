using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("suppliers");
        builder.HasKey(supplier => supplier.Id);
        builder.Property(supplier => supplier.Id).HasColumnName("id");
        builder.Property(supplier => supplier.CompanyName).HasColumnName("company_name").HasMaxLength(160).IsRequired();
        builder.Property(supplier => supplier.ContactName).HasColumnName("contact_name").HasMaxLength(120).IsRequired();
        builder.Property(supplier => supplier.ContactTitle).HasColumnName("contact_title").HasMaxLength(80);
        builder.Property(supplier => supplier.Address).HasColumnName("address").HasMaxLength(200);
        builder.Property(supplier => supplier.City).HasColumnName("city").HasMaxLength(80).IsRequired();
        builder.Property(supplier => supplier.Region).HasColumnName("region").HasMaxLength(80);
        builder.Property(supplier => supplier.PostalCode).HasColumnName("postal_code").HasMaxLength(20);
        builder.Property(supplier => supplier.Country).HasColumnName("country").HasMaxLength(80).IsRequired();
        builder.Property(supplier => supplier.Phone).HasColumnName("phone").HasMaxLength(40);
        builder.Property(supplier => supplier.Fax).HasColumnName("fax").HasMaxLength(40);
        builder.Property(supplier => supplier.HomePage).HasColumnName("home_page").HasMaxLength(200);
    }
}
