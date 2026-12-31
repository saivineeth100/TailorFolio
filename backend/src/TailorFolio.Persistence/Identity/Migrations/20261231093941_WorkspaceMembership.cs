using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261231093941_WorkspaceMembership : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Workspaces_OwnerId",
            table: "Workspaces");

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "Workspaces",
            type: "character varying(80)",
            maxLength: 80,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WorkspaceMembers",
            columns: table => new
            {
                SpaceId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkspaceMembers", x => new { x.SpaceId, x.UserId });
                table.ForeignKey(
                    name: "FK_WorkspaceMembers_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_WorkspaceMembers_Workspaces_SpaceId",
                    column: x => x.SpaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "AspNetUsers",
            columns: new[] { "Id", "AccessFailedCount", "ConcurrencyStamp", "Email", "EmailConfirmed", "LockoutEnabled", "LockoutEnd", "NormalizedEmail", "NormalizedUserName", "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "SecurityStamp", "TwoFactorEnabled", "UserName" },
            values: new object[,]
            {
                { "08ee4606-e0a0-4e91-8dfc-7585bfb21a32", 0, "972d6969-74e3-4652-8010-9f855f5301a7", "editor@example.test", true, true, null, "EDITOR@EXAMPLE.TEST", "EDITOR@EXAMPLE.TEST", "AQAAAAIAAYagAAAAEDlkii3xGPJq1120vyQ6sDs/rbeUP5rz6TpnNsxkIA7GMsacVsVNs1KKU3D07BsO9Q==", null, false, "fec8b332-4f8d-42b5-848d-19bb7728d7e5", false, "editor@example.test" },
                { "42246d6c-26a8-448b-99cc-a578561aa718", 0, "78523b5f-3cd7-4d11-bdd0-7a4e9a685e88", "reviewer@example.test", true, true, null, "REVIEWER@EXAMPLE.TEST", "REVIEWER@EXAMPLE.TEST", "AQAAAAIAAYagAAAAENM5IqkQEqc02LekTaCJFVlFDmwa0unpfwEvp6fvijfPdyKi8qnZKEio0CnohMskkw==", null, false, "4e06caab-6a27-4d73-a4b6-fd0395ef2f07", false, "reviewer@example.test" },
                { "92111a73-0c16-4ab6-b270-e2df8ce3b7cf", 0, "66e35c45-e047-4893-a991-60320fcd41a9", "viewer@example.test", true, true, null, "VIEWER@EXAMPLE.TEST", "VIEWER@EXAMPLE.TEST", "AQAAAAIAAYagAAAAEE4iBhMzQCehNj3+rwXdhkqL8dt9QRbvAd5Aua6I0L4/i2hJMRguGrAmS2MaL+5IzA==", null, false, "0601182a-e636-4077-9245-bedf01356e8f", false, "viewer@example.test" },
                { "fe41944b-47b9-430f-ad9a-285fc872ea41", 0, "b7b53aaf-c7d1-4ef6-bd1c-7715491fb2fa", "admin@example.test", true, true, null, "ADMIN@EXAMPLE.TEST", "ADMIN@EXAMPLE.TEST", "AQAAAAIAAYagAAAAEEvAcNN4Lk46u/wtjQTGZ6NXW0DYcTWuGPX/ViCAMbxD+xlUKRM8kVsWxVtLJFt8MA==", null, false, "859005bf-4c79-44a4-b6c3-0604be3bde83", false, "admin@example.test" }
            });

        migrationBuilder.UpdateData(
            table: "Workspaces",
            keyColumn: "Id",
            keyValue: new Guid("11a4f616-a05c-48e5-86b8-33ed129ef220"),
            column: "Name",
            value: null);

        migrationBuilder.InsertData(
            table: "AspNetUserRoles",
            columns: new[] { "RoleId", "UserId" },
            values: new object[,]
            {
                { "User", "08ee4606-e0a0-4e91-8dfc-7585bfb21a32" },
                { "User", "42246d6c-26a8-448b-99cc-a578561aa718" },
                { "User", "92111a73-0c16-4ab6-b270-e2df8ce3b7cf" },
                { "User", "fe41944b-47b9-430f-ad9a-285fc872ea41" }
            });

        migrationBuilder.InsertData(
            table: "Workspaces",
            columns: new[] { "Id", "Name", "OwnerId", "PolicyVersion" },
            values: new object[] { new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"), "TailorFolio Studio", "fe41944b-47b9-430f-ad9a-285fc872ea41", 1 });

        migrationBuilder.InsertData(
            table: "WorkspaceMembers",
            columns: new[] { "SpaceId", "UserId", "Role" },
            values: new object[,]
            {
                { new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"), "08ee4606-e0a0-4e91-8dfc-7585bfb21a32", "Editor" },
                { new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"), "42246d6c-26a8-448b-99cc-a578561aa718", "Reviewer" },
                { new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"), "92111a73-0c16-4ab6-b270-e2df8ce3b7cf", "Viewer" },
                { new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"), "e7c502a9-33d0-4c7d-b738-bfae18fd9981", "Editor" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_Workspaces_OwnerId",
            table: "Workspaces",
            column: "OwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_WorkspaceMembers_UserId",
            table: "WorkspaceMembers",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WorkspaceMembers");

        migrationBuilder.DropIndex(
            name: "IX_Workspaces_OwnerId",
            table: "Workspaces");

        migrationBuilder.DeleteData(
            table: "AspNetUserRoles",
            keyColumns: new[] { "RoleId", "UserId" },
            keyValues: new object[] { "User", "08ee4606-e0a0-4e91-8dfc-7585bfb21a32" });

        migrationBuilder.DeleteData(
            table: "AspNetUserRoles",
            keyColumns: new[] { "RoleId", "UserId" },
            keyValues: new object[] { "User", "42246d6c-26a8-448b-99cc-a578561aa718" });

        migrationBuilder.DeleteData(
            table: "AspNetUserRoles",
            keyColumns: new[] { "RoleId", "UserId" },
            keyValues: new object[] { "User", "92111a73-0c16-4ab6-b270-e2df8ce3b7cf" });

        migrationBuilder.DeleteData(
            table: "AspNetUserRoles",
            keyColumns: new[] { "RoleId", "UserId" },
            keyValues: new object[] { "User", "fe41944b-47b9-430f-ad9a-285fc872ea41" });

        migrationBuilder.DeleteData(
            table: "Workspaces",
            keyColumn: "Id",
            keyValue: new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"));

        migrationBuilder.DeleteData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyValue: "08ee4606-e0a0-4e91-8dfc-7585bfb21a32");

        migrationBuilder.DeleteData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyValue: "42246d6c-26a8-448b-99cc-a578561aa718");

        migrationBuilder.DeleteData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyValue: "92111a73-0c16-4ab6-b270-e2df8ce3b7cf");

        migrationBuilder.DeleteData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyValue: "fe41944b-47b9-430f-ad9a-285fc872ea41");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "Workspaces");

        migrationBuilder.CreateIndex(
            name: "IX_Workspaces_OwnerId",
            table: "Workspaces",
            column: "OwnerId",
            unique: true);
    }
}
