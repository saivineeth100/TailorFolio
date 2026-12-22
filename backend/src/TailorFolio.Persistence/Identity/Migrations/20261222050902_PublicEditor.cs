using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261222050902_PublicEditor : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddCheckConstraint(
            name: "shared_editor_user_only",
            table: "AspNetUserRoles",
            sql: "\"UserId\" <> 'e7c502a9-33d0-4c7d-b738-bfae18fd9981' OR \"RoleId\" = 'User'");

        // This is the public User login documented in README. Do not replace existing accounts.
        // PostgreSQL generates fresh stamps and sets the owner for the forced workspace policy.
        migrationBuilder.Sql("""
            INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
                "EmailConfirmed", "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "PhoneNumberConfirmed",
                "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ('e7c502a9-33d0-4c7d-b738-bfae18fd9981', 'editor@tailorfolio.invalid', 'EDITOR@TAILORFOLIO.INVALID',
                'editor@tailorfolio.invalid', 'EDITOR@TAILORFOLIO.INVALID', true,
                'AQAAAAIAAYagAAAAEHwETdy2TU5r8c8m7yERxNdcqBvd/P4Gi58f85gmOKMjpSiEboLv3SiklR0WQNCSOg==',
                gen_random_uuid()::text, gen_random_uuid()::text, false, false, true, 0);

            INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
                VALUES ('e7c502a9-33d0-4c7d-b738-bfae18fd9981', 'User');

            SET LOCAL app.owner_id = 'e7c502a9-33d0-4c7d-b738-bfae18fd9981';
            INSERT INTO "Workspaces" ("Id", "OwnerId", "PolicyVersion")
                VALUES (gen_random_uuid(), 'e7c502a9-33d0-4c7d-b738-bfae18fd9981', 1);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyColumnType: "text",
            keyValue: "e7c502a9-33d0-4c7d-b738-bfae18fd9981");

        migrationBuilder.DropCheckConstraint(
            name: "shared_editor_user_only",
            table: "AspNetUserRoles");
    }
}
