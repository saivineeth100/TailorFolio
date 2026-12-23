using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261222171057_ClientGrants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ClientGrants",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                Issuer = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Permissions = table.Column<string>(type: "jsonb", nullable: false),
                Revoked = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClientGrants", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ClientGrants_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
        // PostgreSQL requires explicit policies even for the table owner.
        migrationBuilder.Sql("""
            ALTER TABLE "ClientGrants" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ClientGrants" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "ClientGrants" USING (
                "Actor" = current_setting('app.owner_id', true) AND EXISTS (
                    SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId" AND w."OwnerId" = "Actor"));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ClientGrants");
    }
}
