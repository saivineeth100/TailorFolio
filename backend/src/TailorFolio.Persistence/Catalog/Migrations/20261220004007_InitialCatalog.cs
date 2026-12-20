using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Catalog.Migrations;

/// <inheritdoc />
public partial class _20261220004007_InitialCatalog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "built_in_components",
            columns: table => new
            {
                Id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_built_in_components", x => new { x.Id, x.Version });
            });

        migrationBuilder.InsertData(
            table: "built_in_components",
            columns: new[] { "Id", "Version" },
            values: new object[] { "heading", 1 });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "built_in_components");
    }
}
