using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Query;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

namespace TailorFolio.Persistence.Identity;

// PostgreSQL enforces tenant boundaries even for queries outside EF. Npgsql has no
// model API for forced RLS or revocation triggers. Apply these to both scripts and Migrate.
#pragma warning disable EF1001 // Npgsql requires its singleton options in the generator constructor.
internal sealed class WorkspacePolicies(MigrationsSqlGeneratorDependencies dependencies,
    INpgsqlSingletonOptions options, IQuerySqlGeneratorFactory queries)
    : NpgsqlMigrationsSqlGenerator(dependencies, options, queries)
#pragma warning restore EF1001
{
    public override IReadOnlyList<MigrationCommand> Generate(IReadOnlyList<MigrationOperation> operations,
        IModel? model = null, MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        var result = operations.ToList();
        var drops = operations.OfType<DropTableOperation>().Select(table => table.Name).ToHashSet();
        List<string> teardown = [];
        if (drops.Contains("PublishedResume"))
            teardown.Add("DROP FUNCTION public.publish_homepage(uuid, uuid, uuid, uuid);");

        var dropsPending = operations.OfType<DropColumnOperation>()
            .Any(column => column.Table == "WebLinkRequests" && column.Name == "Pending");
        if (dropsPending)
            teardown.Add(WebLinkQueueRollback);
        if (dropsPending || drops.Contains("DistributionLinks") || drops.Contains("ResumeDistributions"))
            teardown.Add("DROP VIEW IF EXISTS public.worker_measurement_links;");
        if (drops.Contains("EngagementDecisions"))
            teardown.Add("""DROP POLICY IF EXISTS classify_web_page_requests ON public."WebPageRequests";""");
        if (drops.Contains("WebLinkRequests"))
            teardown.Add("""DROP POLICY IF EXISTS recipient_measurement_slot ON public."DistributionLinks";""");
        if (drops.Contains("DistributionLinks"))
            teardown.Add("""
                DROP TRIGGER withdraw_distribution_links ON "ResumeDistributions";
                DROP FUNCTION public.withdraw_distribution_links();
                """);

        if (drops.Contains("Workspaces"))
        {
            // Owner policies depend on Workspaces even after EF has dropped foreign keys.
            teardown.Add("DROP VIEW IF EXISTS public.worker_schedule, public.worker_finished;");
            foreach (var name in drops.Where(name => name != "Workspaces"))
                teardown.Add($"DROP POLICY IF EXISTS owner_only ON {Dependencies.SqlGenerationHelper.DelimitIdentifier(name)};");
        }
        if (teardown.Count > 0)
            result.Insert(0, new SqlOperation { Sql = string.Join("\n", teardown) });

        foreach (var table in operations.OfType<CreateTableOperation>())
        {
            if (table.Name == "PublishedResume")
                result.Add(new SqlOperation { Sql = HomepagePolicy });
            if (table.Name != "Workspaces" && !table.Columns.Any(c => c.Name == "WorkspaceId")) continue;
            var identifier = Dependencies.SqlGenerationHelper.DelimitIdentifier(table.Name);
            var condition = table.Name == "Workspaces"
                ? "\"OwnerId\" = current_setting('app.owner_id', true)"
                : """
                  EXISTS (SELECT 1 FROM "Workspaces" w WHERE w."Id" = "WorkspaceId"
                      AND w."OwnerId" = current_setting('app.owner_id', true))
                  """;
            if (table.Name is "ClientGrants" or "DraftProposals")
                condition += """ AND "Actor" = current_setting('app.owner_id', true)""";
            result.Add(new SqlOperation
            {
                Sql = $"""
                    ALTER TABLE {identifier} ENABLE ROW LEVEL SECURITY;
                    ALTER TABLE {identifier} FORCE ROW LEVEL SECURITY;
                    CREATE POLICY owner_only ON {identifier} USING ({condition});
                    """
            });
            if (table.Name == "ResumeDistributions")
                result.Add(new SqlOperation { Sql = """
                    CREATE POLICY recipient_read ON "ResumeDistributions" FOR SELECT USING (
                        "Reference" = current_setting('app.share_ref', true)
                        AND NOT "PrivateExport" AND "RevokedAt" IS NULL AND "ExpiresAt" > statement_timestamp());
                    """ });
            if (table.Name == "DistributionLinks")
                result.Add(new SqlOperation { Sql = LinkPolicy });
        }
        return base.Generate(result, model, options);
    }

    // The prior schema treats every row as processed. Refuse rollback while pending rows remain.
    private const string WebLinkQueueRollback = """
        LOCK TABLE public."WebLinkRequests" IN ACCESS EXCLUSIVE MODE;
        SET LOCAL row_security = off;
        DO $link_queue$
        BEGIN
            IF EXISTS (SELECT FROM public."WebLinkRequests" WHERE "Pending") THEN
                RAISE EXCEPTION 'Drain or discard pending web link events before downgrading';
            END IF;
        END
        $link_queue$;
        DROP POLICY IF EXISTS recipient_link_request ON public."WebLinkRequests";
        DROP POLICY IF EXISTS promote_web_link_queue ON public."WebLinkRequests";
        DROP POLICY IF EXISTS delete_web_link_queue ON public."WebLinkRequests";
        DROP POLICY IF EXISTS read_web_link_queue ON public."WebLinkRequests";
        """;

    // Allow publication of an approved revision without direct API write access.
    private const string HomepagePolicy = """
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
        """;

    private const string LinkPolicy = """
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
        """;
}
