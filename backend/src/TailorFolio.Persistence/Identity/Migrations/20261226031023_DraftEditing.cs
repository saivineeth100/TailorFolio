using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261226031023_DraftEditing : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid[]>(
            name: "Excluded",
            table: "Drafts",
            type: "uuid[]",
            nullable: false,
            defaultValueSql: "'{}'::uuid[]");

        migrationBuilder.AddColumn<Guid[]>(
            name: "Pinned",
            table: "Drafts",
            type: "uuid[]",
            nullable: false,
            defaultValueSql: "'{}'::uuid[]");

        migrationBuilder.AddColumn<Guid[]>(
            name: "Preferred",
            table: "Drafts",
            type: "uuid[]",
            nullable: false,
            defaultValueSql: "'{}'::uuid[]");

        migrationBuilder.AddColumn<bool>(
            name: "Hidden",
            table: "DraftFields",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "Locked",
            table: "DraftFields",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "Replacement",
            table: "DraftFields",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WordingOptions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<int>(type: "integer", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WordingOptions", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_WordingOptions_ProfileFields_WorkspaceId_Record_SourceVersi~",
                    columns: x => new { x.WorkspaceId, x.Record, x.SourceVersion, x.Key },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WordingOptions_WorkspaceId_Record_Key_Id",
            table: "WordingOptions",
            columns: new[] { "WorkspaceId", "Record", "Key", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_WordingOptions_WorkspaceId_Record_SourceVersion_Key",
            table: "WordingOptions",
            columns: new[] { "WorkspaceId", "Record", "SourceVersion", "Key" });

        // EF does not model PostgreSQL owner policies.
        migrationBuilder.Sql("""
            ALTER TABLE "WordingOptions" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "WordingOptions" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "WordingOptions" USING (
                EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                    AND w."OwnerId" = current_setting('app.owner_id', true)));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WordingOptions");

        migrationBuilder.DropColumn(
            name: "Excluded",
            table: "Drafts");

        migrationBuilder.DropColumn(
            name: "Pinned",
            table: "Drafts");

        migrationBuilder.DropColumn(
            name: "Preferred",
            table: "Drafts");

        migrationBuilder.DropColumn(
            name: "Hidden",
            table: "DraftFields");

        migrationBuilder.DropColumn(
            name: "Locked",
            table: "DraftFields");

        migrationBuilder.DropColumn(
            name: "Replacement",
            table: "DraftFields");
    }
}
