using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261229105003_WebLinkRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WebLinkRequests",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Distribution = table.Column<Guid>(type: "uuid", nullable: false),
                Occurrence = table.Column<Guid>(type: "uuid", nullable: false),
                Intent = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
                Navigation = table.Column<Guid>(type: "uuid", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                CollectionVersion = table.Column<int>(type: "integer", nullable: false),
                ObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DetailUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                AggregateUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WebLinkRequests", x => new { x.WorkspaceId, x.Distribution, x.Occurrence, x.Intent });
                table.CheckConstraint("web_link_request_retention", " \"ObservedAt\" < \"DetailUntil\" AND \"DetailUntil\" <= \"AggregateUntil\" ");
                table.ForeignKey(
                    name: "FK_WebLinkRequests_DistributionLinks_WorkspaceId_Distribution_~",
                    columns: x => new { x.WorkspaceId, x.Distribution, x.Occurrence },
                    principalTable: "DistributionLinks",
                    principalColumns: new[] { "WorkspaceId", "Distribution", "Occurrence" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WebLinkRequests_DetailUntil",
            table: "WebLinkRequests",
            column: "DetailUntil");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WebLinkRequests");
    }
}
