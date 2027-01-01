using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20270101140513_PdfLinkRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "distribution_measurement_versions",
            table: "ResumeDistributions");

        migrationBuilder.AddColumn<bool>(
            name: "FromPdf",
            table: "WebLinkRequests",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddCheckConstraint(
            name: "distribution_measurement_versions",
            table: "ResumeDistributions",
            sql: "\"MeasurementRequested\" BETWEEN 0 AND 31\nAND (\"MeasurementPolicyVersion\" IS NULL OR (\"MeasurementPolicyVersion\" > 0 AND \"MeasurementRequested\" <> 0))\nAND (NOT \"PrivateExport\" OR \"MeasurementRequested\" = 0)\nAND ((\"MeasurementDisabledAt\" IS NULL AND \"CollectionVersion\" = 1)\n     OR (\"MeasurementDisabledAt\" IS NOT NULL AND \"CollectionVersion\" = 2 AND \"MeasurementRequested\" <> 0))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "distribution_measurement_versions",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "FromPdf",
            table: "WebLinkRequests");

        migrationBuilder.AddCheckConstraint(
            name: "distribution_measurement_versions",
            table: "ResumeDistributions",
            sql: "\"MeasurementRequested\" BETWEEN 0 AND 15\nAND (\"MeasurementPolicyVersion\" IS NULL OR (\"MeasurementPolicyVersion\" > 0 AND \"MeasurementRequested\" <> 0))\nAND (NOT \"PrivateExport\" OR \"MeasurementRequested\" = 0)\nAND ((\"MeasurementDisabledAt\" IS NULL AND \"CollectionVersion\" = 1)\n     OR (\"MeasurementDisabledAt\" IS NOT NULL AND \"CollectionVersion\" = 2 AND \"MeasurementRequested\" <> 0))");
    }
}
