using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261227071723_DistributionPdf : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "AllowPdfDownload",
            table: "ResumeDistributions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "PdfJob",
            table: "ResumeDistributions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "PdfReady",
            table: "ResumeDistributions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeDistributions_PdfJob",
            table: "ResumeDistributions",
            column: "PdfJob",
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "distribution_pdf_ready_requires_job",
            table: "ResumeDistributions",
            sql: "NOT \"PdfReady\" OR \"PdfJob\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_ResumeDistributions_PdfJob",
            table: "ResumeDistributions");

        migrationBuilder.DropCheckConstraint(
            name: "distribution_pdf_ready_requires_job",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "AllowPdfDownload",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "PdfJob",
            table: "ResumeDistributions");

        migrationBuilder.DropColumn(
            name: "PdfReady",
            table: "ResumeDistributions");
    }
}
