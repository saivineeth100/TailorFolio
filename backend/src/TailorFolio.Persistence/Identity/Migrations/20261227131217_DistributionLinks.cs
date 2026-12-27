using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261227131217_DistributionLinks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DistributionLinks",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Distribution = table.Column<Guid>(type: "uuid", nullable: false),
                Occurrence = table.Column<Guid>(type: "uuid", nullable: false),
                Slot = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Destination = table.Column<string>(type: "text", nullable: false),
                Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Disabled = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DistributionLinks", x => new { x.WorkspaceId, x.Distribution, x.Occurrence });
                table.CheckConstraint("distribution_link_reference_mode", "(\"Mode\" = 'Unmeasured') = (\"Reference\" IS NOT NULL)\nAND \"Mode\" IN ('Direct', 'Unmeasured', 'Disabled')");
                table.ForeignKey(
                    name: "FK_DistributionLinks_ResumeDistributions_WorkspaceId_Distribut~",
                    columns: x => new { x.WorkspaceId, x.Distribution },
                    principalTable: "ResumeDistributions",
                    principalColumns: new[] { "WorkspaceId", "Id" });
            });

        migrationBuilder.CreateIndex(
            name: "IX_DistributionLinks_Reference",
            table: "DistributionLinks",
            column: "Reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DistributionLinks_WorkspaceId_Distribution_Slot",
            table: "DistributionLinks",
            columns: new[] { "WorkspaceId", "Distribution", "Slot" },
            unique: true);

        migrationBuilder.Sql("""
            ALTER TABLE "DistributionLinks" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "DistributionLinks" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "DistributionLinks" USING (
                EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                    AND w."OwnerId" = current_setting('app.owner_id', true)));
            CREATE POLICY recipient_read ON "DistributionLinks" FOR SELECT USING (
                "Reference" = current_setting('app.link_ref', true)
                AND NOT "Disabled" AND "ExpiresAt" > statement_timestamp());

            -- Keep link capabilities scoped to their own rows. A rollback to an older API
            -- must still disable these rows when it withdraws a distribution.
            CREATE FUNCTION public.withdraw_distribution_links() RETURNS trigger
            LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
            BEGIN
                UPDATE public."DistributionLinks" SET "Disabled" = true
                    WHERE "WorkspaceId" = NEW."WorkspaceId" AND "Distribution" = NEW."Id"
                    AND "Mode" = 'Unmeasured' AND NOT "Disabled";
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER withdraw_distribution_links AFTER UPDATE OF "RevokedAt" ON "ResumeDistributions"
                FOR EACH ROW WHEN (OLD."RevokedAt" IS NULL AND NEW."RevokedAt" IS NOT NULL)
                EXECUTE FUNCTION public.withdraw_distribution_links();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Shares with substituted or disabled links cannot serve the original revision on downgrade.
        migrationBuilder.Sql("""
            DROP TRIGGER withdraw_distribution_links ON "ResumeDistributions";
            DROP FUNCTION public.withdraw_distribution_links();
            SET LOCAL row_security = off;
            UPDATE "ResumeDistributions" share SET "RevokedAt" = statement_timestamp()
                WHERE share."RevokedAt" IS NULL AND EXISTS (
                    SELECT 1 FROM "DistributionLinks" link
                    WHERE link."WorkspaceId" = share."WorkspaceId" AND link."Distribution" = share."Id"
                        AND link."Mode" <> 'Direct');
            """);
        migrationBuilder.DropTable(
            name: "DistributionLinks");
    }
}
