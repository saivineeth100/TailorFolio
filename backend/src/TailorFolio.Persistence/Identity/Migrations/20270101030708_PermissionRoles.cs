using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20270101030708_PermissionRoles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Role",
            table: "WorkspaceMembers",
            type: "character varying(48)",
            maxLength: 48,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(12)",
            oldMaxLength: 12);

        migrationBuilder.CreateTable(
            name: "PermissionAssignments",
            columns: table => new
            {
                Scope = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Draft = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionAssignments", x => new { x.Scope, x.UserId, x.Draft });
                table.ForeignKey(
                    name: "FK_PermissionAssignments_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PermissionChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Scope = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Subject = table.Column<string>(type: "text", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                Before = table.Column<string>(type: "text", nullable: true),
                After = table.Column<string>(type: "text", nullable: true),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionChanges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PermissionRoles",
            columns: table => new
            {
                Scope = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                Rights = table.Column<string[]>(type: "text[]", nullable: false),
                Version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionRoles", x => new { x.Scope, x.Name });
            });

        migrationBuilder.CreateIndex(
            name: "IX_PermissionAssignments_UserId",
            table: "PermissionAssignments",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_PermissionChanges_Scope_At",
            table: "PermissionChanges",
            columns: new[] { "Scope", "At" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PermissionAssignments");

        migrationBuilder.DropTable(
            name: "PermissionChanges");

        migrationBuilder.DropTable(
            name: "PermissionRoles");

        migrationBuilder.AlterColumn<string>(
            name: "Role",
            table: "WorkspaceMembers",
            type: "character varying(12)",
            maxLength: 12,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(48)",
            oldMaxLength: 48);
    }
}
