using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261229044426_PdfDownloadRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PdfDownloadRequests",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Distribution = table.Column<Guid>(type: "uuid", nullable: false),
                Intent = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
                PdfJob = table.Column<Guid>(type: "uuid", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                CollectionVersion = table.Column<int>(type: "integer", nullable: false),
                ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DetailUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AggregateUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PdfDownloadRequests", x => new { x.WorkspaceId, x.Distribution, x.Intent });
                table.CheckConstraint("pdf_download_request_retention", " \"ObservedAt\" < \"DetailUntil\" AND \"DetailUntil\" <= \"AggregateUntil\" ");
                table.ForeignKey(
                    name: "FK_PdfDownloadRequests_ResumeDistributions_WorkspaceId_Distrib~",
                    columns: x => new { x.WorkspaceId, x.Distribution },
                    principalTable: "ResumeDistributions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PdfDownloadRequests_DetailUntil",
            table: "PdfDownloadRequests",
            column: "DetailUntil");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PdfDownloadRequests");
    }
}
