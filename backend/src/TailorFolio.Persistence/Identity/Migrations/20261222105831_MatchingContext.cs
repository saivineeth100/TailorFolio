using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261222105831_MatchingContext : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EvidenceVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Setting = table.Column<string>(type: "text", nullable: false),
                Roles = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                Projects = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                Excluded = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EvidenceVersions", x => new { x.WorkspaceId, x.Record, x.Version });
                table.ForeignKey(
                    name: "FK_EvidenceVersions_ProfileRecords_WorkspaceId_Record",
                    columns: x => new { x.WorkspaceId, x.Record },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "JobVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Label = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Company = table.Column<string>(type: "text", nullable: true),
                Description = table.Column<string>(type: "text", nullable: true),
                ExcludedRecords = table.Column<Guid[]>(type: "uuid[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_JobVersions", x => new { x.WorkspaceId, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_JobVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "VocabularyVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Undo = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VocabularyVersions", x => new { x.WorkspaceId, x.Version });
                table.ForeignKey(
                    name: "FK_VocabularyVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TagTerms",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Aliases = table.Column<string[]>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TagTerms", x => new { x.WorkspaceId, x.Version, x.Id });
                table.ForeignKey(
                    name: "FK_TagTerms_VocabularyVersions_WorkspaceId_Version",
                    columns: x => new { x.WorkspaceId, x.Version },
                    principalTable: "VocabularyVersions",
                    principalColumns: new[] { "WorkspaceId", "Version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TagLinks",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Term = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                Approval = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TagLinks", x => new { x.WorkspaceId, x.Version, x.Term, x.Record });
                table.ForeignKey(
                    name: "FK_TagLinks_ProfileRecords_WorkspaceId_Record",
                    columns: x => new { x.WorkspaceId, x.Record },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TagLinks_TagTerms_WorkspaceId_Version_Term",
                    columns: x => new { x.WorkspaceId, x.Version, x.Term },
                    principalTable: "TagTerms",
                    principalColumns: new[] { "WorkspaceId", "Version", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EvidenceVersions_WorkspaceId_RequestId",
            table: "EvidenceVersions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_JobVersions_WorkspaceId_RequestId",
            table: "JobVersions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TagLinks_WorkspaceId_Record",
            table: "TagLinks",
            columns: new[] { "WorkspaceId", "Record" });

        migrationBuilder.CreateIndex(
            name: "IX_VocabularyVersions_WorkspaceId_RequestId",
            table: "VocabularyVersions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        // EF has no model API for PostgreSQL row policies. Enforce them even for the table owner.
        foreach (var table in new[] { "JobVersions", "EvidenceVersions", "VocabularyVersions", "TagTerms", "TagLinks" })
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
            name: "EvidenceVersions");

        migrationBuilder.DropTable(
            name: "JobVersions");

        migrationBuilder.DropTable(
            name: "TagLinks");

        migrationBuilder.DropTable(
            name: "TagTerms");

        migrationBuilder.DropTable(
            name: "VocabularyVersions");
    }
}
