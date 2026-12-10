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
        builder.Property(category => category.Name).HasColumnName("name").HasMaxLength(Category.NameMaxLength).IsRequired();
        builder.Property(category => category.Description).HasColumnName("description").HasColumnType("text").IsRequired();
        builder.Property(category => category.Picture).HasColumnName("picture").HasColumnType("bytea").IsRequired();
        builder.Property(category => category.PictureContentType).HasColumnName("picture_content_type").HasMaxLength(Category.PictureContentTypeMaxLength).IsRequired();
        builder.Property(category => category.CreatedAt).HasColumnName("created_at").IsRequired();

        // La unicidad del nombre (sin distinguir mayúsculas) la impone el índice ux_categories_name_lower,
        // creado en la migración porque es un índice sobre una expresión: lower(name).
    }
}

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

        builder.HasIndex(supplier => supplier.CompanyName).HasDatabaseName("ix_suppliers_company_name");
        builder.HasIndex(supplier => supplier.PostalCode).HasDatabaseName("ix_suppliers_postal_code");
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public const string NameTrigramIndex = "ix_products_product_name_trgm";

    public const string QuantityTrigramIndex = "ix_products_quantity_per_unit_trgm";

    public const string DiscontinuedIndex = "ix_products_discontinued_created_at_id";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");
        builder.HasKey(product => product.Id);
        builder.Property(product => product.Id).HasColumnName("id");
        builder.Property(product => product.ProductName).HasColumnName("product_name").HasMaxLength(Product.ProductNameMaxLength).IsRequired();
        builder.Property(product => product.SupplierId).HasColumnName("supplier_id");
        builder.Property(product => product.CategoryId).HasColumnName("category_id");
        builder.Property(product => product.QuantityPerUnit).HasColumnName("quantity_per_unit").HasMaxLength(Product.QuantityPerUnitMaxLength).IsRequired();
        builder.Property(product => product.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(18,2)").HasPrecision(18, 2).IsRequired();
        builder.Property(product => product.UnitsInStock).HasColumnName("units_in_stock").IsRequired();
        builder.Property(product => product.UnitsOnOrder).HasColumnName("units_on_order").IsRequired();
        builder.Property(product => product.ReorderLevel).HasColumnName("reorder_level").IsRequired();
        builder.Property(product => product.Discontinued).HasColumnName("discontinued").IsRequired();
        builder.Property(product => product.CreatedAt).HasColumnName("created_at");

        // Concurrencia optimista con la columna de sistema xmin: no añade columnas a la tabla.
        builder.Property(product => product.Version).IsRowVersion();

        builder.HasIndex(product => product.CategoryId);
        builder.HasIndex(product => product.SupplierId);
        builder.HasIndex(product => new { product.CategoryId, product.Discontinued, product.UnitPrice })
            .HasDatabaseName("ix_products_category_discontinued_price");

        // Un índice por cada orden admitido, con el id como desempate: la paginación es estable y no ordena en disco.
        builder.HasIndex(product => new { product.CreatedAt, product.Id }).HasDatabaseName("ix_products_created_at_id");
        builder.HasIndex(product => new { product.UnitPrice, product.Id }).HasDatabaseName("ix_products_unit_price_id");
        builder.HasIndex(product => new { product.UnitsInStock, product.Id }).HasDatabaseName("ix_products_units_in_stock_id");
        builder.HasIndex(product => new { product.ProductName, product.Id }).HasDatabaseName("ix_products_product_name_id");

        // Los descontinuados son pocos: un índice parcial los encuentra sin recorrer la tabla y casi no cuesta al insertar.
        builder.HasIndex(product => new { product.CreatedAt, product.Id }, DiscontinuedIndex).HasFilter("discontinued");

        // La búsqueda mira dos columnas con OR; con un índice de trigramas en cada una PostgreSQL puede combinarlos.
        builder.HasIndex(product => product.ProductName, NameTrigramIndex).HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(product => product.QuantityPerUnit, QuantityTrigramIndex).HasMethod("gin").HasOperators("gin_trgm_ops");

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

public sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).HasColumnName("id");
        builder.Property(user => user.Username).HasColumnName("username").HasMaxLength(UserAccount.UsernameMaxLength).IsRequired();
        builder.Property(user => user.PasswordHash).HasColumnName("password_hash").HasMaxLength(500).IsRequired();
        builder.Property(user => user.Role).HasColumnName("role").HasMaxLength(40).IsRequired();
        builder.Property(user => user.CreatedAt).HasColumnName("created_at");
        builder.HasIndex(user => user.Username).IsUnique();
    }
}

public sealed class BulkJobConfiguration : IEntityTypeConfiguration<BulkJob>
{
    public void Configure(EntityTypeBuilder<BulkJob> builder)
    {
        builder.ToTable("bulk_jobs");
        builder.HasKey(job => job.Id);
        builder.Property(job => job.Id).HasColumnName("id");
        builder.Property(job => job.RequestedCount).HasColumnName("requested_count");
        builder.Property(job => job.CategoryNames).HasColumnName("category_names").HasColumnType("text[]").IsRequired();
        builder.Property(job => job.RequestedBy).HasColumnName("requested_by").HasMaxLength(BulkJob.RequestedByMaxLength).IsRequired();
        builder.Property(job => job.Status).HasColumnName("status");
        builder.Property(job => job.InsertedCount).HasColumnName("inserted_count");
        builder.Property(job => job.ElapsedMilliseconds).HasColumnName("elapsed_ms");
        builder.Property(job => job.Error).HasColumnName("error").HasMaxLength(BulkJob.ErrorMaxLength);
        builder.Property(job => job.Attempts).HasColumnName("attempts");
        builder.Property(job => job.LeaseToken).HasColumnName("lease_token");
        builder.Property(job => job.LockedUntil).HasColumnName("locked_until");
        builder.Property(job => job.CreatedAt).HasColumnName("created_at");
        builder.Property(job => job.StartedAt).HasColumnName("started_at");
        builder.Property(job => job.FinishedAt).HasColumnName("finished_at");

        // Índice parcial: solo los trabajos sin cerrar (en cola, en curso o cargados), que son los que busca el trabajador.
        builder.HasIndex(job => job.CreatedAt)
            .HasDatabaseName("ix_bulk_jobs_pending")
            .HasFilter("status IN (0, 1, 4)");
    }
}
