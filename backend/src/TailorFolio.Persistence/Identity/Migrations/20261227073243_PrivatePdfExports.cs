using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261227073243_PrivatePdfExports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "PrivateExport",
            table: "ResumeDistributions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.Sql("""
            ALTER POLICY recipient_read ON "ResumeDistributions" USING (
                "Reference" = current_setting('app.share_ref', true)
                AND NOT "PrivateExport"
                AND "RevokedAt" IS NULL AND "ExpiresAt" > statement_timestamp());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The older policy cannot distinguish owner-only exports from recipient links.
        migrationBuilder.Sql("""
            SET LOCAL row_security = off;
            UPDATE "ResumeDistributions" SET "RevokedAt" = statement_timestamp()
                WHERE "PrivateExport" AND "RevokedAt" IS NULL;
            ALTER POLICY recipient_read ON "ResumeDistributions" USING (
                "Reference" = current_setting('app.share_ref', true)
                AND "RevokedAt" IS NULL AND "ExpiresAt" > statement_timestamp());
            """);
        migrationBuilder.DropColumn(
            name: "PrivateExport",
            table: "ResumeDistributions");
    }
}
