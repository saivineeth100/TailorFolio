using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261226090634_DemoLogin : Migration
{
    private const string Original = "editor@tailorfolio.invalid";
    private const string Demo = "demo@user.com";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Rotate(migrationBuilder, Original, Demo,
            "AQAAAAIAAYagAAAAELYsRr8rmNCXqjI9je/TfR+yYRGmzhqgiO7ycdSonmt+xK9xCwdvJAkfnTYpsPqkDA==");

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        Rotate(migrationBuilder, Demo, Original,
            "AQAAAAIAAYagAAAAEHwETdy2TU5r8c8m7yERxNdcqBvd/P4Gi58f85gmOKMjpSiEboLv3SiklR0WQNCSOg==");

    // Only migration constants and Identity password hashes are interpolated. Identity's email
    // index is not unique, so serialize the collision check with registrations in both directions.
    private static void Rotate(MigrationBuilder migrationBuilder, string previous, string next, string hash) =>
        migrationBuilder.Sql($"""
            LOCK TABLE "AspNetUsers" IN SHARE ROW EXCLUSIVE MODE;
            DO $demo$
            DECLARE
                editor constant text := 'e7c502a9-33d0-4c7d-b738-bfae18fd9981';
            BEGIN
                IF EXISTS (SELECT 1 FROM "AspNetUsers" WHERE "Id" <> editor
                    AND ("NormalizedEmail" = '{next.ToUpperInvariant()}' OR "NormalizedUserName" = '{next.ToUpperInvariant()}')) THEN
                    RAISE EXCEPTION 'Shared editor login conflicts with another account';
                END IF;

                UPDATE "AspNetUsers"
                SET "Email" = '{next}', "NormalizedEmail" = '{next.ToUpperInvariant()}',
                    "UserName" = '{next}', "NormalizedUserName" = '{next.ToUpperInvariant()}',
                    "PasswordHash" = '{hash}', "AccessFailedCount" = 0,
                    "SecurityStamp" = gen_random_uuid()::text, "ConcurrencyStamp" = gen_random_uuid()::text
                WHERE "Id" = editor AND "NormalizedEmail" = '{previous.ToUpperInvariant()}'
                    AND "NormalizedUserName" = '{previous.ToUpperInvariant()}';
            END $demo$;
            """);
}
