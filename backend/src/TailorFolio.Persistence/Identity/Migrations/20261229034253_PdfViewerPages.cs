using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261229034253_PdfViewerPages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PdfViewerPages",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Distribution = table.Column<Guid>(type: "uuid", nullable: false),
                Session = table.Column<Guid>(type: "uuid", nullable: false),
                Page = table.Column<int>(type: "integer", nullable: false),
                ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PdfViewerPages", x => new { x.WorkspaceId, x.Distribution, x.Session, x.Page });
                table.CheckConstraint("pdf_viewer_page_number", " \"Page\" >= 1 ");
                table.ForeignKey(
                    name: "FK_PdfViewerPages_PdfViewerRequests_WorkspaceId_Distribution_S~",
                    columns: x => new { x.WorkspaceId, x.Distribution, x.Session },
                    principalTable: "PdfViewerRequests",
                    principalColumns: new[] { "WorkspaceId", "Distribution", "Session" },
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PdfViewerPages");
    }
}
