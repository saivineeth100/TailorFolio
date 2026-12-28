using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261228120817_DistributionMeasurement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CollectionVersion",
            table: "ResumeDistributions",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "MeasurementDisabledAt",
            table: "ResumeDistributions",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MeasurementPolicyVersion",
            table: "ResumeDistributions",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MeasurementRequested",
            table: "ResumeDistributions",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddCheckConstraint(
            name: "distribution_measurement_versions",
            table: "ResumeDistributions",
            sql: "\"MeasurementRequested\" BETWEEN 0 AND 15\nAND (\"MeasurementPolicyVersion\" IS NULL OR (\"MeasurementPolicyVersion\" > 0 AND \"MeasurementRequested\" <> 0))\nAND (NOT \"PrivateExport\" OR \"MeasurementRequested\" = 0)\nAND ((\"MeasurementDisabledAt\" IS NULL AND \"CollectionVersion\" = 1)\n     OR (\"MeasurementDisabledAt\" IS NOT NULL AND \"CollectionVersion\" = 2 AND \"MeasurementRequested\" <> 0))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "distribution_measurement_versions",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "CollectionVersion",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "MeasurementDisabledAt",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "MeasurementPolicyVersion",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "MeasurementRequested",
            table: "ResumeDistributions");
    }
}
