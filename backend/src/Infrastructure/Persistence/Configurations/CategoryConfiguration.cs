using Asisya.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asisya.Infrastructure.Persistence.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(category => category.Id);
        builder.Property(category => category.Id).HasColumnName("id");
        builder.Property(category => category.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        builder.Property(category => category.Description).HasColumnName("description").HasColumnType("text").IsRequired();
        builder.Property(category => category.Picture).HasColumnName("picture").HasColumnType("bytea").IsRequired();
        builder.Property(category => category.PictureContentType).HasColumnName("picture_content_type").HasMaxLength(80).IsRequired();
        builder.Property(category => category.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.HasIndex(category => category.Name).IsUnique();
    }
}
