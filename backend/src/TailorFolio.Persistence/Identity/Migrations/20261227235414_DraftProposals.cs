using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261227235414_DraftProposals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DraftProposals",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Item = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                SourceRecord = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<int>(type: "integer", nullable: false),
                DraftVersion = table.Column<int>(type: "integer", nullable: false),
                Application = table.Column<Guid>(type: "uuid", nullable: false),
                JobVersion = table.Column<int>(type: "integer", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                GrantId = table.Column<Guid>(type: "uuid", nullable: true),
                GrantVersion = table.Column<int>(type: "integer", nullable: true),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Text = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                AppliedVersion = table.Column<int>(type: "integer", nullable: true),
                PreviousReplacement = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftProposals", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("proposal_grant_pair", "(\"GrantId\" IS NULL) = (\"GrantVersion\" IS NULL)");
                table.CheckConstraint("proposal_state", "(\"State\" = 'Accepted') = (\"AppliedVersion\" IS NOT NULL)\nAND (\"AppliedVersion\" IS NOT NULL OR \"PreviousReplacement\" IS NULL)\nAND \"State\" IN ('Pending', 'Accepted', 'Rejected', 'Undone')");
                table.ForeignKey(
                    name: "FK_DraftProposals_ClientGrants_WorkspaceId_GrantId",
                    columns: x => new { x.WorkspaceId, x.GrantId },
                    principalTable: "ClientGrants",
                    principalColumns: new[] { "WorkspaceId", "Id" });
                table.ForeignKey(
                    name: "FK_DraftProposals_DraftFields_WorkspaceId_DraftId_Item_Key",
                    columns: x => new { x.WorkspaceId, x.DraftId, x.Item, x.Key },
                    principalTable: "DraftFields",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Item", "Key" });
                table.ForeignKey(
                    name: "FK_DraftProposals_ProfileFields_WorkspaceId_SourceRecord_Sourc~",
                    columns: x => new { x.WorkspaceId, x.SourceRecord, x.SourceVersion, x.Key },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" });
            });

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_Actor_Client_RequestId",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "Actor", "Client", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_DraftId_Item_Key",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "DraftId", "Item", "Key" });

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_GrantId",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "GrantId" });

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_SourceRecord_SourceVersion_Key",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "SourceRecord", "SourceVersion", "Key" });

        migrationBuilder.Sql("""
            ALTER TABLE "DraftProposals" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "DraftProposals" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "DraftProposals" USING (
                "Actor" = current_setting('app.owner_id', true)
                AND EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                    AND w."OwnerId" = current_setting('app.owner_id', true)));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DraftProposals");
    }
}
