using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TailorFolio.Persistence.Catalog.Migrations;

/// <inheritdoc />
public partial class _20261228053125_InitialCatalog : Migration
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
            values: new object[,]
            {
                { "about-record", 1 },
                { "achievement-record", 1 },
                { "award-record", 1 },
                { "bullet-list", 1 },
                { "certification-record", 1 },
                { "contact-item", 1 },
                { "contact-record", 1 },
                { "contribution-record", 1 },
                { "course-record", 1 },
                { "custom-record", 1 },
                { "date-range", 1 },
                { "education-record", 1 },
                { "employment-record", 1 },
                { "heading", 1 },
                { "language-record", 1 },
                { "license-record", 1 },
                { "link", 1 },
                { "project-record", 1 },
                { "publication-record", 1 },
                { "skill-record", 1 },
                { "spacer", 1 },
                { "text", 1 },
                { "volunteering-record", 1 }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "built_in_components");
    }
}
