using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TailorFolio.Persistence.Catalog.Migrations;

/// <inheritdoc />
public partial class _20261226034328_BuiltInCatalog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "built_in_components",
            columns: new[] { "Id", "Version" },
            values: new object[,]
            {
                { "bullet-list", 1 },
                { "contact-item", 1 },
                { "date-range", 1 },
                { "link", 1 },
                { "spacer", 1 },
                { "text", 1 }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "bullet-list", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "contact-item", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "date-range", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "link", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "spacer", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "text", 1 });
    }
}
