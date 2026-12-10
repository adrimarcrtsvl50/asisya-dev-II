using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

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
