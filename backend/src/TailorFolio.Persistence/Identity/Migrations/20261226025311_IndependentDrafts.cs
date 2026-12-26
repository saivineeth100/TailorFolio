using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261226025311_IndependentDrafts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Drafts",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Application = table.Column<Guid>(type: "uuid", nullable: true),
                ApplicationVersion = table.Column<int>(type: "integer", nullable: true),
                Parent = table.Column<Guid>(type: "uuid", nullable: true),
                ParentVersion = table.Column<int>(type: "integer", nullable: true),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestFingerprint = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Drafts", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("draft_application_pair", "(\"Application\" IS NULL) = (\"ApplicationVersion\" IS NULL)");
                table.CheckConstraint("draft_parent_pair", "(\"Parent\" IS NULL) = (\"ParentVersion\" IS NULL)");
                table.ForeignKey(
                    name: "FK_Drafts_Drafts_WorkspaceId_Parent",
                    columns: x => new { x.WorkspaceId, x.Parent },
                    principalTable: "Drafts",
                    principalColumns: new[] { "WorkspaceId", "Id" });
                table.ForeignKey(
                    name: "FK_Drafts_JobVersions_WorkspaceId_Application_ApplicationVersi~",
                    columns: x => new { x.WorkspaceId, x.Application, x.ApplicationVersion },
                    principalTable: "JobVersions",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version" });
                table.ForeignKey(
                    name: "FK_Drafts_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DraftFields",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Item = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Origin = table.Column<Guid>(type: "uuid", nullable: false),
                SourceRecord = table.Column<Guid>(type: "uuid", nullable: true),
                SourceVersion = table.Column<int>(type: "integer", nullable: true),
                OriginalText = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftFields", x => new { x.WorkspaceId, x.DraftId, x.Item, x.Key });
                table.CheckConstraint("draft_field_content", "(\"SourceRecord\" IS NOT NULL AND \"SourceVersion\" IS NOT NULL AND \"OriginalText\" IS NULL)\nOR (\"SourceRecord\" IS NULL AND \"SourceVersion\" IS NULL AND \"OriginalText\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_DraftFields_Drafts_WorkspaceId_DraftId",
                    columns: x => new { x.WorkspaceId, x.DraftId },
                    principalTable: "Drafts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DraftFields_ProfileFields_WorkspaceId_SourceRecord_SourceVe~",
                    columns: x => new { x.WorkspaceId, x.SourceRecord, x.SourceVersion, x.Key },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" });
            });

        migrationBuilder.CreateIndex(
            name: "IX_DraftFields_WorkspaceId_DraftId_Position",
            table: "DraftFields",
            columns: new[] { "WorkspaceId", "DraftId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftFields_WorkspaceId_SourceRecord_SourceVersion_Key",
            table: "DraftFields",
            columns: new[] { "WorkspaceId", "SourceRecord", "SourceVersion", "Key" });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_Application_ApplicationVersion",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "Application", "ApplicationVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_Parent",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "Parent" });

        // PostgreSQL policies keep draft rows private even if a query omits the workspace filter.
        foreach (var table in new[] { "Drafts", "DraftFields" })
        {
            migrationBuilder.Sql($"""
                ALTER TABLE "{table}" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "{table}" FORCE ROW LEVEL SECURITY;
                CREATE POLICY owner_only ON "{table}" USING (
                    EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                        AND w."OwnerId" = current_setting('app.owner_id', true)));
                """);
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DraftFields");

        migrationBuilder.DropTable(
            name: "Drafts");
    }
}
