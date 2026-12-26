using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261226095024_DesignPersistence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DesignVersion",
            table: "Drafts",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CustomComponentVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Definition = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomComponentVersions", x => new { x.WorkspaceId, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_CustomComponentVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DraftDesignVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                SavedDraftVersion = table.Column<int>(type: "integer", nullable: false),
                Document = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftDesignVersions", x => new { x.WorkspaceId, x.DraftId, x.Version });
                table.ForeignKey(
                    name: "FK_DraftDesignVersions_Drafts_WorkspaceId_DraftId",
                    columns: x => new { x.WorkspaceId, x.DraftId },
                    principalTable: "Drafts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DraftPlacements",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: false),
                Placement = table.Column<string>(type: "text", nullable: false),
                Node = table.Column<string>(type: "text", nullable: false),
                Item = table.Column<Guid>(type: "uuid", nullable: false),
                Active = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftPlacements", x => new { x.WorkspaceId, x.DraftId, x.DesignVersion, x.Placement });
                table.ForeignKey(
                    name: "FK_DraftPlacements_DraftDesignVersions_WorkspaceId_DraftId_Des~",
                    columns: x => new { x.WorkspaceId, x.DraftId, x.DesignVersion },
                    principalTable: "DraftDesignVersions",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DraftDesignVersions_WorkspaceId_DraftId_SavedDraftVersion",
            table: "DraftDesignVersions",
            columns: new[] { "WorkspaceId", "DraftId", "SavedDraftVersion" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftPlacements_WorkspaceId_DraftId_DesignVersion_Item",
            table: "DraftPlacements",
            columns: new[] { "WorkspaceId", "DraftId", "DesignVersion", "Item" });

        // The draft and its first design can be inserted together when forking. Check the pointer at commit.
        migrationBuilder.Sql("""
            ALTER TABLE "Drafts" ADD CONSTRAINT "draft_active_design"
            FOREIGN KEY ("WorkspaceId", "Id", "DesignVersion")
            REFERENCES "DraftDesignVersions" ("WorkspaceId", "DraftId", "Version")
            DEFERRABLE INITIALLY DEFERRED;
            """);

        foreach (var table in new[] { "CustomComponentVersions", "DraftDesignVersions", "DraftPlacements" })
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
        migrationBuilder.Sql("""ALTER TABLE "Drafts" DROP CONSTRAINT "draft_active_design";""");
        migrationBuilder.DropTable(
            name: "CustomComponentVersions");

        migrationBuilder.DropTable(
            name: "DraftPlacements");

        migrationBuilder.DropTable(
            name: "DraftDesignVersions");

        migrationBuilder.DropColumn(
            name: "DesignVersion",
            table: "Drafts");
    }
}
