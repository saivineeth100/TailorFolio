using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261228000920_HomepageDefault : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "PublicationId",
            table: "PublishedResume",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RevisionId",
            table: "PublishedResume",
            type: "uuid",
            nullable: true);

        // The API may copy an approved revision but cannot write arbitrary homepage JSON.
        migrationBuilder.Sql("""
            CREATE FUNCTION public.publish_homepage(workspace_id uuid, draft_id uuid, revision_id uuid, expected uuid)
            RETURNS uuid LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $publish$
            DECLARE
                actor text := current_setting('app.owner_id', true);
                publication uuid;
            BEGIN
                INSERT INTO public."PublishedResume" AS homepage ("Id", "Bundle", "RevisionId", "PublicationId")
                SELECT 1, r."Bundle", r."Id", gen_random_uuid()
                FROM public."ResumeRevisions" r
                JOIN public."Workspaces" w ON w."Id" = r."WorkspaceId"
                JOIN public."AspNetUsers" u ON u."Id" = w."OwnerId"
                WHERE w."Id" = workspace_id AND w."OwnerId" = actor
                    AND actor <> 'e7c502a9-33d0-4c7d-b738-bfae18fd9981'
                    AND u."EmailConfirmed" AND (u."LockoutEnd" IS NULL OR u."LockoutEnd" <= now())
                    AND EXISTS (SELECT FROM public."AspNetUserRoles" WHERE "UserId" = actor AND "RoleId" = 'Admin')
                    AND EXISTS (SELECT FROM public."AspNetUserRoles" WHERE "UserId" = actor AND "RoleId" = 'User')
                    AND r."DraftId" = draft_id AND r."Id" = revision_id AND r."Bundle"->>'formatVersion' = '1'
                    AND (expected IS NULL OR EXISTS (SELECT FROM public."PublishedResume" WHERE "PublicationId" = expected))
                ON CONFLICT ("Id") DO UPDATE
                    SET "Bundle" = EXCLUDED."Bundle", "RevisionId" = EXCLUDED."RevisionId",
                        "PublicationId" = EXCLUDED."PublicationId"
                    WHERE homepage."PublicationId" IS NOT DISTINCT FROM expected
                RETURNING "PublicationId" INTO publication;
                RETURN publication;
            END;
            $publish$;
            REVOKE ALL ON FUNCTION public.publish_homepage(uuid, uuid, uuid, uuid) FROM PUBLIC;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP FUNCTION public.publish_homepage(uuid, uuid, uuid, uuid);");
        migrationBuilder.DropColumn(
            name: "PublicationId",
            table: "PublishedResume");

        migrationBuilder.DropColumn(
            name: "RevisionId",
            table: "PublishedResume");
    }
}
