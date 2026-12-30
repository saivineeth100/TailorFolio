using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261229174633_EngagementDecisions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EngagementDecisions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Distribution = table.Column<Guid>(type: "uuid", nullable: false),
                Navigation = table.Column<Guid>(type: "uuid", nullable: true),
                Occurrence = table.Column<Guid>(type: "uuid", nullable: true),
                Intent = table.Column<Guid>(type: "uuid", nullable: true),
                RuleVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Classification = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Automation = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EngagementDecisions", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("engagement_decision_automation", " (\"Classification\" = 'SuspectedAutomation') = (\"Automation\" IS NOT NULL) ");
                table.CheckConstraint("engagement_decision_source", "(\"Navigation\" IS NOT NULL AND \"Occurrence\" IS NULL AND \"Intent\" IS NULL)\nOR (\"Navigation\" IS NULL AND \"Occurrence\" IS NOT NULL AND \"Intent\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_EngagementDecisions_WebLinkRequests_WorkspaceId_Distributio~",
                    columns: x => new { x.WorkspaceId, x.Distribution, x.Occurrence, x.Intent },
                    principalTable: "WebLinkRequests",
                    principalColumns: new[] { "WorkspaceId", "Distribution", "Occurrence", "Intent" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EngagementDecisions_WebPageRequests_WorkspaceId_Distributio~",
                    columns: x => new { x.WorkspaceId, x.Distribution, x.Navigation },
                    principalTable: "WebPageRequests",
                    principalColumns: new[] { "WorkspaceId", "Distribution", "Navigation" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "engagement_link_version",
            table: "EngagementDecisions",
            columns: new[] { "WorkspaceId", "Distribution", "Occurrence", "Intent", "RuleVersion" },
            unique: true,
            filter: " \"Occurrence\" IS NOT NULL ");

        migrationBuilder.CreateIndex(
            name: "engagement_navigation_version",
            table: "EngagementDecisions",
            columns: new[] { "WorkspaceId", "Distribution", "Navigation", "RuleVersion" },
            unique: true,
            filter: " \"Navigation\" IS NOT NULL ");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EngagementDecisions");
    }
}
