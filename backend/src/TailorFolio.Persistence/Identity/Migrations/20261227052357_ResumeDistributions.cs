using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261227052357_ResumeDistributions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ResumeDistributions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
                Reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Bundle = table.Column<string>(type: "jsonb", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResumeDistributions", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ResumeDistributions_ResumeRevisions_WorkspaceId_Revision",
                    columns: x => new { x.WorkspaceId, x.Revision },
                    principalTable: "ResumeRevisions",
                    principalColumns: new[] { "WorkspaceId", "Id" });
            });

        migrationBuilder.CreateIndex(
            name: "IX_ResumeDistributions_Reference",
            table: "ResumeDistributions",
            column: "Reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeDistributions_WorkspaceId_Revision",
            table: "ResumeDistributions",
            columns: new[] { "WorkspaceId", "Revision" });

        migrationBuilder.Sql("""
            ALTER TABLE "ResumeDistributions" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "ResumeDistributions" FORCE ROW LEVEL SECURITY;
            CREATE POLICY owner_only ON "ResumeDistributions" USING (
                EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                    AND w."OwnerId" = current_setting('app.owner_id', true)));
            CREATE POLICY recipient_read ON "ResumeDistributions" FOR SELECT USING (
                "Reference" = current_setting('app.share_ref', true)
                AND "RevokedAt" IS NULL AND "ExpiresAt" > statement_timestamp());
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ResumeDistributions");
    }
}
