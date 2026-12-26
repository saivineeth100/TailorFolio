using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261226214850_ResumeRevisions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "StartingRevision",
            table: "Drafts",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ResumeRevisions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                DraftVersion = table.Column<int>(type: "integer", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestFingerprint = table.Column<string>(type: "text", nullable: false),
                Restoration = table.Column<string>(type: "jsonb", nullable: false),
                Bundle = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResumeRevisions", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ResumeRevisions_DraftDesignVersions_WorkspaceId_DraftId_Des~",
                    columns: x => new { x.WorkspaceId, x.DraftId, x.DesignVersion },
                    principalTable: "DraftDesignVersions",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Version" });
            });

        migrationBuilder.CreateTable(
            name: "RevisionSources",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<int>(type: "integer", nullable: false),
                Field = table.Column<string>(type: "text", nullable: false),
                Recipient = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RevisionSources", x => new { x.WorkspaceId, x.RevisionId, x.Record, x.SourceVersion, x.Field });
                table.ForeignKey(
                    name: "FK_RevisionSources_ProfileFields_WorkspaceId_Record_SourceVers~",
                    columns: x => new { x.WorkspaceId, x.Record, x.SourceVersion, x.Field },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" });
                table.ForeignKey(
                    name: "FK_RevisionSources_ResumeRevisions_WorkspaceId_RevisionId",
                    columns: x => new { x.WorkspaceId, x.RevisionId },
                    principalTable: "ResumeRevisions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_StartingRevision",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "StartingRevision" });

        migrationBuilder.CreateIndex(
            name: "IX_ResumeRevisions_WorkspaceId_DraftId_DesignVersion",
            table: "ResumeRevisions",
            columns: new[] { "WorkspaceId", "DraftId", "DesignVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_ResumeRevisions_WorkspaceId_DraftId_Number",
            table: "ResumeRevisions",
            columns: new[] { "WorkspaceId", "DraftId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeRevisions_WorkspaceId_RequestId",
            table: "ResumeRevisions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RevisionSources_WorkspaceId_Record_RevisionId",
            table: "RevisionSources",
            columns: new[] { "WorkspaceId", "Record", "RevisionId" });

        migrationBuilder.CreateIndex(
            name: "IX_RevisionSources_WorkspaceId_Record_SourceVersion_Field",
            table: "RevisionSources",
            columns: new[] { "WorkspaceId", "Record", "SourceVersion", "Field" });

        migrationBuilder.Sql("""
            ALTER TABLE "ResumeRevisions" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ResumeRevisions" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "ResumeRevisions" USING (
                EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                    AND w."OwnerId" = current_setting('app.owner_id', true)));
            ALTER TABLE "RevisionSources" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "RevisionSources" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "RevisionSources" USING (
                EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                    AND w."OwnerId" = current_setting('app.owner_id', true)));
            """);

        migrationBuilder.AddForeignKey(
            name: "FK_Drafts_ResumeRevisions_WorkspaceId_StartingRevision",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "StartingRevision" },
            principalTable: "ResumeRevisions",
            principalColumns: new[] { "WorkspaceId", "Id" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Drafts_ResumeRevisions_WorkspaceId_StartingRevision",
            table: "Drafts");

        migrationBuilder.DropTable(
            name: "RevisionSources");

        migrationBuilder.DropTable(
            name: "ResumeRevisions");

        migrationBuilder.DropIndex(
            name: "IX_Drafts_WorkspaceId_StartingRevision",
            table: "Drafts");

        migrationBuilder.DropColumn(
            name: "StartingRevision",
            table: "Drafts");
    }
}
