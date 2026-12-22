using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261222025941_Operations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Defaults",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Paper = table.Column<string>(type: "text", nullable: false),
                Orientation = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Defaults", x => x.WorkspaceId);
                table.ForeignKey(
                    name: "FK_Defaults_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Receipts",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                Operation = table.Column<string>(type: "text", nullable: false),
                Key = table.Column<Guid>(type: "uuid", nullable: false),
                Fingerprint = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Receipts", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Receipts_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Audits",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Operation = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Audits", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Audits_Receipts_WorkspaceId_Id",
                    columns: x => new { x.WorkspaceId, x.Id },
                    principalTable: "Receipts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Events",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Events", x => new { x.WorkspaceId, x.Id, x.Kind });
                table.ForeignKey(
                    name: "FK_Events_Receipts_WorkspaceId_Id",
                    columns: x => new { x.WorkspaceId, x.Id },
                    principalTable: "Receipts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Work",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                State = table.Column<string>(type: "text", nullable: false),
                Attempt = table.Column<int>(type: "integer", nullable: false),
                Available = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Worker = table.Column<string>(type: "text", nullable: true),
                LeaseToken = table.Column<Guid>(type: "uuid", nullable: true),
                Expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Result = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Work", x => new { x.WorkspaceId, x.Id, x.Kind });
                table.ForeignKey(
                    name: "FK_Work_Events_WorkspaceId_Id_Kind",
                    columns: x => new { x.WorkspaceId, x.Id, x.Kind },
                    principalTable: "Events",
                    principalColumns: new[] { "WorkspaceId", "Id", "Kind" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_WorkspaceId_Actor_Client_Operation_Key",
            table: "Receipts",
            columns: new[] { "WorkspaceId", "Actor", "Client", "Operation", "Key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Work_WorkspaceId_State_Available",
            table: "Work",
            columns: new[] { "WorkspaceId", "State", "Available" });

        foreach (var table in new[] { "Defaults", "Receipts", "Events", "Audits", "Work" })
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
            name: "Audits");

        migrationBuilder.DropTable(
            name: "Defaults");

        migrationBuilder.DropTable(
            name: "Work");

        migrationBuilder.DropTable(
            name: "Events");

        migrationBuilder.DropTable(
            name: "Receipts");
    }
}
