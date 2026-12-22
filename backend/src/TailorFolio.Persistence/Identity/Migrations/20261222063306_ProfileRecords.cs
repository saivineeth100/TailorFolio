using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261222063306_ProfileRecords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ProfileRecords",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                ParentId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileRecords", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ProfileRecords_ProfileRecords_WorkspaceId_ParentId",
                    columns: x => new { x.WorkspaceId, x.ParentId },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ProfileRecords_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfileVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                ManualOnly = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileVersions", x => new { x.WorkspaceId, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_ProfileVersions_ProfileRecords_WorkspaceId_Id",
                    columns: x => new { x.WorkspaceId, x.Id },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfileFields",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
                Visibility = table.Column<string>(type: "text", nullable: false),
                ManualOnly = table.Column<bool>(type: "boolean", nullable: false),
                Label = table.Column<string>(type: "text", nullable: true),
                Descriptive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileFields", x => new { x.WorkspaceId, x.Id, x.Version, x.Key });
                table.ForeignKey(
                    name: "FK_ProfileFields_ProfileVersions_WorkspaceId_Id_Version",
                    columns: x => new { x.WorkspaceId, x.Id, x.Version },
                    principalTable: "ProfileVersions",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ProfileRecords_WorkspaceId_ParentId",
            table: "ProfileRecords",
            columns: new[] { "WorkspaceId", "ParentId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProfileVersions_WorkspaceId_Client_RequestId",
            table: "ProfileVersions",
            columns: new[] { "WorkspaceId", "Client", "RequestId" },
            unique: true);

        // EF has no model API for PostgreSQL row policies. Enforce them even for the table owner.
        foreach (var table in new[] { "ProfileRecords", "ProfileVersions", "ProfileFields" })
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
            name: "ProfileFields");

        migrationBuilder.DropTable(
            name: "ProfileVersions");

        migrationBuilder.DropTable(
            name: "ProfileRecords");
    }
}
