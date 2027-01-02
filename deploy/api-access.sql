-- PostgreSQL permissions only. The deployment role reconciles grants atomically.
-- The API role runs the same policy read-only to verify effective access and RLS.
DO $policy$
DECLARE
    repair boolean := current_user = 'postgres';
    rule record;
    target regclass;
    action text;
    field text;
    expected boolean;
    readable text[];
    access_check text;
    web_request_share constant text := $share$
        EXISTS (SELECT FROM "ResumeDistributions" share
        WHERE share."Reference" = current_setting('app.share_ref', true)
            AND share."WorkspaceId" = "WebPageRequests"."WorkspaceId"
            AND share."Id" = "WebPageRequests"."Distribution"
            AND share."Revision" = "WebPageRequests"."Revision"
            AND share."MeasurementPolicyVersion" = "WebPageRequests"."PolicyVersion"
            AND share."CollectionVersion" = "WebPageRequests"."CollectionVersion"
            AND (share."MeasurementRequested" & 1) = 1
            AND share."MeasurementDisabledAt" IS NULL
            AND NOT share."PrivateExport" AND share."RevokedAt" IS NULL
            AND share."ExpiresAt" > statement_timestamp()
            AND "WebPageRequests"."AggregateUntil" <= share."ExpiresAt")
    $share$;
    web_request_navigation constant text := $navigation$
        "Navigation"::text = current_setting('app.web_navigation', true)
        AND "DetailUntil" > statement_timestamp()
    $navigation$;
    web_link_share constant text := $link_share$
        share."Reference" = current_setting('app.share_ref', true)
        AND CASE WHEN nullif(current_setting('app.pdf_link_job', true), '') IS NULL
            THEN (share."MeasurementRequested" & 8) = 8
            ELSE (share."MeasurementRequested" & 16) = 16 AND share."PdfReady"
                AND share."PdfJob"::text = current_setting('app.pdf_link_job', true) END
        AND share."MeasurementPolicyVersion" IS NOT NULL
        AND share."MeasurementDisabledAt" IS NULL
        AND NOT share."PrivateExport" AND share."RevokedAt" IS NULL
        AND share."ExpiresAt" > statement_timestamp()
    $link_share$;
    viewer_request_share constant text := $viewer$
        EXISTS (SELECT FROM "ResumeDistributions" share
        WHERE share."Reference" = current_setting('app.share_ref', true)
            AND share."WorkspaceId" = "PdfViewerRequests"."WorkspaceId"
            AND share."Id" = "PdfViewerRequests"."Distribution"
            AND share."Revision" = "PdfViewerRequests"."Revision"
            AND share."PdfReady" AND share."PdfJob" = "PdfViewerRequests"."PdfJob"
            AND share."MeasurementPolicyVersion" = "PdfViewerRequests"."PolicyVersion"
            AND share."CollectionVersion" = "PdfViewerRequests"."CollectionVersion"
            AND (share."MeasurementRequested" & 2) = 2
            AND share."MeasurementDisabledAt" IS NULL
            AND NOT share."PrivateExport" AND share."RevokedAt" IS NULL
            AND share."ExpiresAt" > statement_timestamp()
            AND "PdfViewerRequests"."AggregateUntil" <= share."ExpiresAt")
    $viewer$;
    download_request_share constant text := $download$
        EXISTS (SELECT FROM "ResumeDistributions" share
        WHERE share."Reference" = current_setting('app.share_ref', true)
            AND share."WorkspaceId" = "PdfDownloadRequests"."WorkspaceId"
            AND share."Id" = "PdfDownloadRequests"."Distribution"
            AND share."Revision" = "PdfDownloadRequests"."Revision"
            AND share."PdfReady" AND share."PdfJob" = "PdfDownloadRequests"."PdfJob"
            AND share."MeasurementPolicyVersion" = "PdfDownloadRequests"."PolicyVersion"
            AND share."CollectionVersion" = "PdfDownloadRequests"."CollectionVersion"
            AND (share."MeasurementRequested" & 4) = 4
            AND share."AllowPdfDownload"
            AND share."MeasurementDisabledAt" IS NULL
            AND NOT share."PrivateExport" AND share."RevokedAt" IS NULL
            AND share."ExpiresAt" > statement_timestamp()
            AND "PdfDownloadRequests"."AggregateUntil" <= share."ExpiresAt")
    $download$;
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'tailorfolio_api' AND rolcanlogin
        AND NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls)) THEN
        RAISE EXCEPTION 'Expected a restricted API login';
    END IF;
    IF repair THEN
        EXECUTE format('REVOKE ALL ON DATABASE %I FROM PUBLIC', current_database());
        EXECUTE format('GRANT CONNECT ON DATABASE %I TO tailorfolio_api', current_database());
        REVOKE CREATE ON SCHEMA public FROM PUBLIC;
        GRANT USAGE ON SCHEMA public TO tailorfolio_api;
        -- Publishing remains a single compare-and-swap of an approved bundle. A
        -- workspace admin cannot act on another team or manage site accounts.
        CREATE OR REPLACE FUNCTION public.publish_homepage(workspace_id uuid, draft_id uuid, revision_id uuid, expected uuid)
        RETURNS uuid LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog, pg_temp AS $publish$
        DECLARE
            actor text := current_setting('app.owner_id', true);
            publication uuid;
        BEGIN
            INSERT INTO public."PublishedResume" AS homepage ("Id", "Bundle", "RevisionId", "PublicationId")
            SELECT 1, r."Bundle", r."Id", gen_random_uuid()
            FROM public."ResumeRevisions" r
            JOIN public."Workspaces" w ON w."Id" = r."WorkspaceId"
            JOIN public."AspNetUsers" u ON u."Id" = actor
            WHERE w."Id" = workspace_id AND w."DeletedAt" IS NULL
                AND actor <> 'e7c502a9-33d0-4c7d-b738-bfae18fd9981'
                AND u."EmailConfirmed" AND (u."LockoutEnd" IS NULL OR u."LockoutEnd" <= now())
                AND EXISTS (SELECT FROM public."AspNetUserRoles" WHERE "UserId" = actor AND "RoleId" = 'User')
                AND ((EXISTS (SELECT FROM public."AspNetUserRoles" WHERE "UserId" = actor AND "RoleId" = 'Admin')
                       AND (w."OwnerId" = actor OR w."Id" = '86b7e456-4932-47ef-ac2e-02f4bf654941'
                            OR EXISTS (SELECT FROM public."WorkspaceMembers" m WHERE m."UserId" = actor
                               AND m."SpaceId" = w."Id" AND m."Role" = 'Admin')))
                    OR (actor = 'fe41944b-47b9-430f-ad9a-285fc872ea41' AND actor = w."OwnerId"
                        AND w."Id" = '86b7e456-4932-47ef-ac2e-02f4bf654941'
                        AND current_setting('app.demo_publication', true) = 'enabled'))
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
        GRANT EXECUTE ON FUNCTION public.publish_homepage(uuid, uuid, uuid, uuid) TO tailorfolio_api;
        ALTER TABLE "WorkspaceMembers" ENABLE ROW LEVEL SECURITY;
        ALTER TABLE "WorkspaceMembers" FORCE ROW LEVEL SECURITY;
        DROP POLICY IF EXISTS own_membership ON "WorkspaceMembers";
        CREATE POLICY own_membership ON "WorkspaceMembers" FOR SELECT TO tailorfolio_api
            USING ("UserId" = current_setting('app.owner_id', true));
        DROP POLICY IF EXISTS manage_members ON "WorkspaceMembers";
        CREATE POLICY manage_members ON "WorkspaceMembers" TO tailorfolio_api
            USING ("SpaceId"::text = current_setting('app.manage_space', true));
        DROP POLICY IF EXISTS manage_workspace ON "Workspaces";
        CREATE POLICY manage_workspace ON "Workspaces" FOR UPDATE TO tailorfolio_api
            USING ("Id"::text = current_setting('app.manage_space', true));
        DROP POLICY IF EXISTS team_directory ON "Workspaces";
        CREATE POLICY team_directory ON "Workspaces" FOR SELECT TO tailorfolio_api USING (
            "Id"::text = current_setting('app.member_space', true) OR
            "Id"::text = ANY(string_to_array(current_setting('app.member_ids', true), ',')));
        DROP POLICY IF EXISTS recipient_measurement_slot ON "DistributionLinks";
        EXECUTE format('CREATE POLICY recipient_measurement_slot ON "DistributionLinks" FOR SELECT TO tailorfolio_api
            USING ("Slot" = current_setting(''app.link_slot'', true) AND "Mode" = ''Direct''
                AND NOT "Disabled" AND "ExpiresAt" > statement_timestamp()
                AND EXISTS (SELECT FROM "ResumeDistributions" share
                    WHERE share."WorkspaceId" = "DistributionLinks"."WorkspaceId"
                        AND share."Id" = "DistributionLinks"."Distribution" AND %s))', web_link_share);
        DROP POLICY IF EXISTS recipient_link_request ON "WebLinkRequests";
        EXECUTE format('CREATE POLICY recipient_link_request ON "WebLinkRequests" FOR INSERT TO tailorfolio_api
            WITH CHECK ("Pending" AND EXISTS (SELECT FROM "ResumeDistributions" share
                JOIN "DistributionLinks" slot ON slot."WorkspaceId" = share."WorkspaceId" AND slot."Distribution" = share."Id"
                WHERE share."WorkspaceId" = "WebLinkRequests"."WorkspaceId"
                    AND share."Id" = "WebLinkRequests"."Distribution"
                    AND share."Revision" = "WebLinkRequests"."Revision"
                    AND share."MeasurementPolicyVersion" = "WebLinkRequests"."PolicyVersion"
                    AND share."CollectionVersion" = "WebLinkRequests"."CollectionVersion"
                    AND "WebLinkRequests"."AggregateUntil" <= share."ExpiresAt"
                    AND slot."Occurrence" = "WebLinkRequests"."Occurrence"
                    AND slot."Slot" = current_setting(''app.link_slot'', true) AND slot."Mode" = ''Direct''
                    AND NOT slot."Disabled" AND slot."ExpiresAt" > statement_timestamp()
                    AND (slot."Destination" ILIKE ''https://%%'' OR slot."Destination" ILIKE ''http://%%'')
                    AND %s))', web_link_share);
        DROP POLICY IF EXISTS recipient_page_request ON "WebPageRequests";
        DROP POLICY IF EXISTS recipient_page_read ON "WebPageRequests";
        DROP POLICY IF EXISTS recipient_page_visibility ON "WebPageRequests";
        DROP POLICY IF EXISTS recipient_page_signal ON "WebPageRequests";
        EXECUTE format('CREATE POLICY recipient_page_request ON "WebPageRequests" FOR INSERT TO tailorfolio_api
            WITH CHECK (%s)', web_request_share);
        EXECUTE format('CREATE POLICY recipient_page_read ON "WebPageRequests" FOR SELECT TO tailorfolio_api
            USING (%s AND %s)', web_request_share, web_request_navigation);
        EXECUTE format('CREATE POLICY recipient_page_signal ON "WebPageRequests" FOR UPDATE TO tailorfolio_api
            USING (%s AND %s)', web_request_share, web_request_navigation);
        DROP POLICY IF EXISTS recipient_viewer_request ON "PdfViewerRequests";
        DROP POLICY IF EXISTS recipient_viewer_session ON "PdfViewerRequests";
        DROP POLICY IF EXISTS recipient_viewer_page ON "PdfViewerPages";
        EXECUTE format('CREATE POLICY recipient_viewer_request ON "PdfViewerRequests" FOR INSERT TO tailorfolio_api
            WITH CHECK (%s)', viewer_request_share);
        EXECUTE format('CREATE POLICY recipient_viewer_session ON "PdfViewerRequests" FOR SELECT TO tailorfolio_api
            USING (%s AND "Session"::text = current_setting(''app.viewer_session'', true)
                AND "DetailUntil" > statement_timestamp())', viewer_request_share);
        CREATE POLICY recipient_viewer_page ON "PdfViewerPages" FOR INSERT TO tailorfolio_api WITH CHECK (
            EXISTS (SELECT FROM "PdfViewerRequests" viewer
                WHERE viewer."WorkspaceId" = "PdfViewerPages"."WorkspaceId"
                    AND viewer."Distribution" = "PdfViewerPages"."Distribution"
                    AND viewer."Session" = "PdfViewerPages"."Session"
                    AND "PdfViewerPages"."ObservedAt" >= viewer."ObservedAt" + interval '1 second'
                    AND "PdfViewerPages"."ObservedAt" < viewer."DetailUntil"));
        DROP POLICY IF EXISTS recipient_download_request ON "PdfDownloadRequests";
        EXECUTE format('CREATE POLICY recipient_download_request ON "PdfDownloadRequests" FOR INSERT TO tailorfolio_api
            WITH CHECK (%s)', download_request_share);
    ELSIF current_user <> 'tailorfolio_api' THEN
        RAISE EXCEPTION 'Unexpected database role for API access checks';
    ELSIF NOT has_function_privilege('public.publish_homepage(uuid,uuid,uuid,uuid)', 'EXECUTE') THEN
        RAISE EXCEPTION 'Missing homepage publication grant';
    END IF;

    FOR rule IN SELECT * FROM (VALUES
        ('__EFMigrationsHistory', 'SELECT', NULL::text[], false),
        ('__AccountMigrations', 'SELECT', NULL, false),
        ('built_in_components', 'SELECT', NULL, false),
        ('PublishedResume', 'SELECT', NULL, false),
        ('AspNetRoles', 'SELECT', NULL, false),
        ('AspNetUsers', 'SELECT, INSERT, UPDATE, DELETE', NULL, false),
        ('AspNetUserRoles', 'SELECT, INSERT, UPDATE, DELETE', NULL, false),
        ('Sessions', 'SELECT, INSERT, UPDATE, DELETE', NULL, false),
        ('OpenIddictApplications', 'SELECT, INSERT', NULL, false),
        ('OpenIddictAuthorizations', 'SELECT, INSERT, UPDATE, DELETE', NULL, false),
        ('OpenIddictScopes', 'SELECT', NULL, false),
        ('OpenIddictTokens', 'SELECT, INSERT, UPDATE, DELETE', NULL, false),
        ('RoleChanges', 'SELECT, INSERT', NULL, false),
        ('PermissionChanges', 'SELECT, INSERT', NULL, true),
        ('PermissionRoles', 'SELECT, INSERT, DELETE', ARRAY['Rights','Version'], true),
        ('PermissionAssignments', 'SELECT, INSERT, DELETE', ARRAY['Role'], true),
        ('WorkspaceMembers', 'SELECT, INSERT, DELETE', ARRAY['Role'], true),
        ('Workspaces', 'SELECT, INSERT', ARRAY['Name','DeletedAt'], true),
        ('Defaults', 'SELECT, INSERT, UPDATE', NULL, true),
        ('Receipts', 'SELECT, INSERT', NULL, true),
        ('Events', 'INSERT', NULL, true),
        ('Audits', 'INSERT', NULL, true),
        ('ProfileRecords', 'SELECT, INSERT', NULL, true),
        ('ProfileVersions', 'SELECT, INSERT', NULL, true),
        ('ProfileFields', 'SELECT, INSERT', NULL, true),
        ('JobVersions', 'SELECT, INSERT', NULL, true),
        ('EvidenceVersions', 'SELECT, INSERT', NULL, true),
        ('VocabularyVersions', 'SELECT, INSERT', NULL, true),
        ('TagTerms', 'SELECT, INSERT', NULL, true),
        ('TagLinks', 'SELECT, INSERT', NULL, true),
        ('WordingOptions', 'SELECT, INSERT', NULL, true),
        ('CustomComponentVersions', 'SELECT, INSERT', NULL, true),
        ('DraftDesignVersions', 'SELECT, INSERT', NULL, true),
        ('DraftPlacements', 'SELECT, INSERT', NULL, true),
        ('DesignLibraryVersions', 'SELECT, INSERT', NULL, true),
        ('ResumeRevisions', 'SELECT, INSERT', ARRAY['Name'], true),
        ('RevisionSources', 'SELECT, INSERT', NULL, true),
        ('ClientGrants', 'SELECT, INSERT', ARRAY['Revoked','Version'], true),
        ('Drafts', 'SELECT, INSERT', ARRAY['Version','Pinned','Preferred','Excluded','DesignVersion'], true),
        ('DraftFields', 'SELECT, INSERT', ARRAY['SourceVersion','Replacement','Hidden','Locked','Position'], true),
        ('DraftProposals', 'SELECT, INSERT', ARRAY['State','AppliedVersion','PreviousReplacement'], true),
        ('ResumeDistributions', 'SELECT, INSERT', ARRAY['RevokedAt','PdfJob','PdfReady','MeasurementDisabledAt','CollectionVersion'], true),
        ('WebPageRequests', 'INSERT', ARRAY['VisibleAt','PixelAt'], true),
        ('WebLinkRequests', 'INSERT', NULL, true),
        ('PdfViewerRequests', 'INSERT', NULL, true),
        ('PdfDownloadRequests', 'INSERT', NULL, true),
        ('PdfViewerPages', 'INSERT', NULL, true),
        ('EngagementDecisions', NULL, NULL, true),
        ('DistributionLinks', 'SELECT, INSERT', ARRAY['Disabled'], true)
    ) AS policy(relation, permissions, editable, scoped)
    LOOP
        target := format('public.%I', rule.relation)::regclass;
        readable := CASE rule.relation
            WHEN 'WebPageRequests' THEN ARRAY['WorkspaceId','Distribution','Navigation','Revision',
                'PolicyVersion','CollectionVersion','ObservedAt','DetailUntil','VisibleAt','Session','PixelAt']
            WHEN 'WebLinkRequests' THEN ARRAY['WorkspaceId','Distribution','Occurrence','Intent','ObservedAt','DetailUntil','Pending','FromPdf']
            WHEN 'PdfViewerRequests' THEN ARRAY['WorkspaceId','Distribution','Session','ObservedAt','DetailUntil']
            WHEN 'PdfViewerPages' THEN ARRAY['WorkspaceId','Distribution','Session','Page','ObservedAt']
            WHEN 'PdfDownloadRequests' THEN ARRAY['WorkspaceId','Distribution','Intent','ObservedAt','DetailUntil']
            WHEN 'EngagementDecisions' THEN ARRAY['WorkspaceId','Distribution','Navigation','Occurrence','Intent','RuleVersion',
                'Classification','DecidedAt']
            ELSE ARRAY[]::text[] END;
        IF repair THEN
            -- Scope every member operation to a single verified workspace. Keep delegated
            -- grants and proposal rows tied to their original actor even within a team.
            IF rule.relation IN ('PermissionRoles', 'PermissionAssignments', 'PermissionChanges') THEN
                EXECUTE format('ALTER TABLE %s ENABLE ROW LEVEL SECURITY', target);
                EXECUTE format('ALTER TABLE %s FORCE ROW LEVEL SECURITY', target);
                EXECUTE format('DROP POLICY IF EXISTS permission_manager ON %s', target);
                EXECUTE format('CREATE POLICY permission_manager ON %s TO tailorfolio_api USING
                    ("Scope"::text = current_setting(''app.manage_space'', true))', target);
                IF rule.relation <> 'PermissionChanges' THEN
                    access_check := CASE WHEN rule.relation = 'PermissionAssignments'
                        THEN '"UserId" = current_setting(''app.owner_id'', true)'
                        ELSE '"Scope" = ''00000000-0000-0000-0000-000000000000''::uuid OR
                            "Scope"::text = current_setting(''app.member_space'', true) OR
                            "Scope"::text = ANY(string_to_array(current_setting(''app.member_ids'', true), '',''))'
                        END;
                    EXECUTE format('DROP POLICY IF EXISTS permission_read ON %s', target);
                    EXECUTE format('CREATE POLICY permission_read ON %s FOR SELECT TO tailorfolio_api USING (%s)', target, access_check);
                END IF;
            ELSIF rule.scoped AND rule.relation NOT IN ('WorkspaceMembers', 'Workspaces', 'Events') THEN
                access_check := '"WorkspaceId"::text = current_setting(''app.member_space'', true)';
                IF rule.relation IN ('ClientGrants', 'DraftProposals', 'Receipts') THEN
                    access_check := access_check || ' AND "Actor" = current_setting(''app.owner_id'', true)';
                END IF;
                EXECUTE format('DROP POLICY IF EXISTS team_read ON %s', target);
                EXECUTE format('DROP POLICY IF EXISTS team_write ON %s', target);
                EXECUTE format('CREATE POLICY team_read ON %s FOR SELECT TO tailorfolio_api USING (%s)', target, access_check);
                IF rule.relation <> 'Defaults' THEN
                    EXECUTE format('CREATE POLICY team_write ON %s TO tailorfolio_api USING
                        (%s AND "WorkspaceId"::text = current_setting(''app.member_write'', true))', target, access_check);
                END IF;
            END IF;
            EXECUTE format('REVOKE ALL ON TABLE %s FROM tailorfolio_api', target);
            IF rule.permissions IS NOT NULL THEN
                EXECUTE format('GRANT %s ON TABLE %s TO tailorfolio_api', rule.permissions, target);
            END IF;
            FOREACH field IN ARRAY readable LOOP
                EXECUTE format('GRANT SELECT (%I) ON TABLE %s TO tailorfolio_api', field, target);
            END LOOP;
            FOREACH field IN ARRAY coalesce(rule.editable, ARRAY[]::text[]) LOOP
                EXECUTE format('GRANT UPDATE (%I) ON TABLE %s TO tailorfolio_api', field, target);
            END LOOP;
            CONTINUE;
        END IF;

        IF rule.scoped AND (NOT row_security_active(target)
            OR NOT (SELECT relforcerowsecurity FROM pg_class WHERE oid = target)) THEN
            RAISE EXCEPTION 'Check forced workspace isolation on %', target;
        END IF;
        FOREACH action IN ARRAY ARRAY['SELECT','INSERT','UPDATE','DELETE','TRUNCATE','REFERENCES','TRIGGER'] LOOP
            expected := action = ANY(string_to_array(coalesce(rule.permissions, ''), ', '));
            IF has_table_privilege(target, action) <> expected THEN
                RAISE EXCEPTION 'Unexpected % privilege on %', action, target;
            END IF;
            IF NOT expected AND action IN ('SELECT','INSERT','UPDATE','REFERENCES') THEN
                FOR field IN SELECT attname FROM pg_attribute
                    WHERE attrelid = target AND attnum > 0 AND NOT attisdropped
                LOOP
                    expected := (action = 'UPDATE' AND coalesce(field = ANY(rule.editable), false))
                        OR (action = 'SELECT' AND field = ANY(readable));
                    IF has_column_privilege(target, field, action) <> expected THEN
                        RAISE EXCEPTION 'Unexpected % privilege on %.%', action, target, field;
                    END IF;
                END LOOP;
            END IF;
        END LOOP;
    END LOOP;
END $policy$;
