using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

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

        builder.HasOne(employee => employee.Manager)
            .WithMany(employee => employee.DirectReports)
            .HasForeignKey(employee => employee.ReportsTo)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
