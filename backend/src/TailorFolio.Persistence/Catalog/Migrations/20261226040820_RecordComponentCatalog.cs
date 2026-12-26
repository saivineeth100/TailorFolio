using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TailorFolio.Persistence.Catalog.Migrations;

/// <inheritdoc />
public partial class _20261226040820_RecordComponentCatalog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            table: "built_in_components",
            columns: new[] { "Id", "Version" },
            values: new object[,]
            {
                { "about-record", 1 },
                { "achievement-record", 1 },
                { "award-record", 1 },
                { "certification-record", 1 },
                { "contact-record", 1 },
                { "contribution-record", 1 },
                { "course-record", 1 },
                { "custom-record", 1 },
                { "education-record", 1 },
                { "employment-record", 1 },
                { "language-record", 1 },
                { "license-record", 1 },
                { "project-record", 1 },
                { "publication-record", 1 },
                { "skill-record", 1 },
                { "volunteering-record", 1 }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "about-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "achievement-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "award-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "certification-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "contact-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "contribution-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "course-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "custom-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "education-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "employment-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "language-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "license-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "project-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "publication-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "skill-record", 1 });

        migrationBuilder.DeleteData(
            table: "built_in_components",
            keyColumns: new[] { "Id", "Version" },
            keyValues: new object[] { "volunteering-record", 1 });
    }
}
