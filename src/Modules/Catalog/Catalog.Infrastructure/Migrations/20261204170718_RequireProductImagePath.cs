using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalog.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RequireProductImagePath : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Backfill existing rows that have no image before the column becomes
            // required, so they point at the fixed placeholder instead of an empty value.
            migrationBuilder.Sql(
                "UPDATE [Catalog].[Products] SET [ImagePath] = '/images/products/placeholder.svg' " +
                "WHERE [ImagePath] IS NULL OR LTRIM(RTRIM([ImagePath])) = '';");

            migrationBuilder.AlterColumn<string>(
                name: "ImagePath",
                schema: "Catalog",
                table: "Products",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "/images/products/placeholder.svg",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Barcode_OrganizationId",
                schema: "Catalog",
                table: "Products",
                columns: new[] { "Barcode", "OrganizationId" },
                unique: true,
                filter: "[Barcode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_Barcode_OrganizationId",
                schema: "Catalog",
                table: "Products");

            migrationBuilder.AlterColumn<string>(
                name: "ImagePath",
                schema: "Catalog",
                table: "Products",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
        }
    }
}
