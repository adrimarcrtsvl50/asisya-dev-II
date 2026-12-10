using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Asisya.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_products_discontinued",
                table: "products");

            migrationBuilder.DropIndex(
                name: "IX_products_product_name",
                table: "products");

            migrationBuilder.DropIndex(
                name: "IX_products_unit_price",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_units_in_stock",
                table: "products");

            migrationBuilder.DropIndex(
                name: "IX_categories_name",
                table: "categories");

            // El nombre de la categoría es único sin distinguir mayúsculas: lo garantiza la base, no solo la aplicación.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_categories_name_lower ON categories (lower(name));");

            // La migración inicial creó este índice con SQL directo; ahora forma parte del modelo y se vuelve a crear abajo.
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_products_product_name_trgm;");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "products",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<string>(
                name: "title_of_courtesy",
                table: "employees",
                type: "character varying(25)",
                maxLength: 25,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "bulk_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_count = table.Column<int>(type: "integer", nullable: false),
                    category_names = table.Column<string[]>(type: "text[]", nullable: false),
                    requested_by = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    inserted_count = table.Column<int>(type: "integer", nullable: false),
                    elapsed_ms = table.Column<long>(type: "bigint", nullable: false),
                    error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    lease_token = table.Column<Guid>(type: "uuid", nullable: true),
                    locked_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bulk_jobs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_company_name",
                table: "suppliers",
                column: "company_name");

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_postal_code",
                table: "suppliers",
                column: "postal_code");

            migrationBuilder.CreateIndex(
                name: "ix_products_created_at_id",
                table: "products",
                columns: new[] { "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_products_discontinued_created_at_id",
                table: "products",
                columns: new[] { "created_at", "id" },
                filter: "discontinued");

            migrationBuilder.CreateIndex(
                name: "ix_products_product_name_id",
                table: "products",
                columns: new[] { "product_name", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_products_product_name_trgm",
                table: "products",
                column: "product_name")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_products_quantity_per_unit_trgm",
                table: "products",
                column: "quantity_per_unit")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_products_unit_price_id",
                table: "products",
                columns: new[] { "unit_price", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_products_units_in_stock_id",
                table: "products",
                columns: new[] { "units_in_stock", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_order_date",
                table: "orders",
                column: "order_date");

            migrationBuilder.CreateIndex(
                name: "ix_orders_ship_postal_code",
                table: "orders",
                column: "ship_postal_code");

            migrationBuilder.CreateIndex(
                name: "ix_orders_shipped_date",
                table: "orders",
                column: "shipped_date");

            migrationBuilder.CreateIndex(
                name: "ix_employees_last_name",
                table: "employees",
                column: "last_name");

            migrationBuilder.CreateIndex(
                name: "ix_employees_postal_code",
                table: "employees",
                column: "postal_code");

            migrationBuilder.CreateIndex(
                name: "ix_customers_city",
                table: "customers",
                column: "city");

            migrationBuilder.CreateIndex(
                name: "ix_customers_company_name",
                table: "customers",
                column: "company_name");

            migrationBuilder.CreateIndex(
                name: "ix_customers_postal_code",
                table: "customers",
                column: "postal_code");

            migrationBuilder.CreateIndex(
                name: "ix_customers_region",
                table: "customers",
                column: "region");

            migrationBuilder.CreateIndex(
                name: "ix_bulk_jobs_pending",
                table: "bulk_jobs",
                column: "created_at",
                filter: "status IN (0, 1, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bulk_jobs");

            migrationBuilder.DropIndex(
                name: "ix_suppliers_company_name",
                table: "suppliers");

            migrationBuilder.DropIndex(
                name: "ix_suppliers_postal_code",
                table: "suppliers");

            migrationBuilder.DropIndex(
                name: "ix_products_created_at_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_discontinued_created_at_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_product_name_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_product_name_trgm",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_quantity_per_unit_trgm",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_unit_price_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_units_in_stock_id",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_orders_order_date",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_ship_postal_code",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_shipped_date",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_employees_last_name",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_postal_code",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_customers_city",
                table: "customers");

            migrationBuilder.DropIndex(
                name: "ix_customers_company_name",
                table: "customers");

            migrationBuilder.DropIndex(
                name: "ix_customers_postal_code",
                table: "customers");

            migrationBuilder.DropIndex(
                name: "ix_customers_region",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "products");

            migrationBuilder.DropColumn(
                name: "title_of_courtesy",
                table: "employees");

            // La extensión pg_trgm se conserva: ya existía antes de esta migración y el índice siguiente la usa.
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_products_product_name_trgm ON products USING gin (product_name gin_trgm_ops);");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ux_categories_name_lower;");

            migrationBuilder.CreateIndex(
                name: "IX_products_discontinued",
                table: "products",
                column: "discontinued");

            migrationBuilder.CreateIndex(
                name: "IX_products_product_name",
                table: "products",
                column: "product_name");

            migrationBuilder.CreateIndex(
                name: "IX_products_unit_price",
                table: "products",
                column: "unit_price");

            migrationBuilder.CreateIndex(
                name: "ix_products_units_in_stock",
                table: "products",
                column: "units_in_stock");

            migrationBuilder.CreateIndex(
                name: "IX_categories_name",
                table: "categories",
                column: "name",
                unique: true);
        }
    }
}
