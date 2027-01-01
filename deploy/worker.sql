-- Reapply database access only for a provisioned peer login.
BEGIN;
SET LOCAL lock_timeout = '10s';
DO $worker$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'tailorfolio_worker' AND rolcanlogin
        AND NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls)) THEN
        RAISE EXCEPTION 'Expected a restricted worker login';
    END IF;
    IF EXISTS (SELECT FROM pg_class WHERE relnamespace = 'public'::regnamespace
        AND relname IN ('worker_schedule', 'worker_finished', 'worker_measurement_links')
        AND (relkind <> 'v' OR relowner <> current_user::regrole)) THEN
        RAISE EXCEPTION 'Unexpected worker view type or owner';
    END IF;
END
$worker$;
DO $$ BEGIN EXECUTE format('GRANT CONNECT ON DATABASE %I TO tailorfolio_worker', current_database()); END $$;
GRANT USAGE ON SCHEMA public TO tailorfolio_worker;
GRANT SELECT ON "Defaults", "Workspaces", "Receipts", "Events" TO tailorfolio_worker;
GRANT SELECT ("Id", "EmailConfirmed", "LockoutEnd"), UPDATE ("Id") ON "AspNetUsers" TO tailorfolio_worker;
GRANT SELECT, UPDATE ("UserId") ON "AspNetUserRoles" TO tailorfolio_worker;
GRANT SELECT, INSERT, UPDATE ON "Work" TO tailorfolio_worker;
REVOKE ALL ON "WebPageRequests" FROM tailorfolio_worker;
GRANT SELECT ("WorkspaceId", "Distribution", "Navigation", "ObservedAt", "DetailUntil"),
    DELETE ON "WebPageRequests" TO tailorfolio_worker;
DROP POLICY IF EXISTS expire_page_requests ON "WebPageRequests";
CREATE POLICY expire_page_requests ON "WebPageRequests" TO tailorfolio_worker
    USING ("DetailUntil" <= statement_timestamp());
DROP POLICY IF EXISTS classify_web_page_requests ON "WebPageRequests";
CREATE POLICY classify_web_page_requests ON "WebPageRequests" FOR SELECT TO tailorfolio_worker
    USING ("DetailUntil" > statement_timestamp());

-- The worker can compare opaque identifiers against live eligibility without reading share secrets or URLs.
CREATE OR REPLACE VIEW public.worker_measurement_links WITH (security_barrier=true) AS
SELECT share."WorkspaceId", share."Id" AS "Distribution", link."Occurrence", share."Revision",
       share."MeasurementPolicyVersion" AS "PolicyVersion", share."CollectionVersion",
       LEAST(share."ExpiresAt", link."ExpiresAt") AS "ExpiresAt"
FROM public."ResumeDistributions" share
JOIN public."DistributionLinks" link ON link."WorkspaceId" = share."WorkspaceId" AND link."Distribution" = share."Id"
WHERE NOT share."PrivateExport" AND share."RevokedAt" IS NULL AND share."ExpiresAt" > statement_timestamp()
  AND share."MeasurementDisabledAt" IS NULL AND share."MeasurementPolicyVersion" IS NOT NULL
  AND ((share."MeasurementRequested" & 8) = 8 OR (share."PdfReady" AND (share."MeasurementRequested" & 16) = 16))
  AND link."Mode" = 'Direct' AND NOT link."Disabled" AND link."ExpiresAt" > statement_timestamp()
  AND (link."Destination" ILIKE 'https://%' OR link."Destination" ILIKE 'http://%');
REVOKE ALL ON public.worker_measurement_links FROM PUBLIC;
GRANT SELECT ON public.worker_measurement_links TO tailorfolio_worker;

REVOKE ALL ON "WebLinkRequests" FROM tailorfolio_worker;
GRANT SELECT ("WorkspaceId", "Distribution", "Occurrence", "Intent", "Revision", "PolicyVersion",
    "CollectionVersion", "ObservedAt", "DetailUntil", "AggregateUntil", "Pending", "FromPdf"),
    UPDATE ("Pending"), DELETE ON "WebLinkRequests" TO tailorfolio_worker;
DROP POLICY IF EXISTS expire_web_link_requests ON "WebLinkRequests";
DROP POLICY IF EXISTS read_web_link_queue ON "WebLinkRequests";
DROP POLICY IF EXISTS promote_web_link_queue ON "WebLinkRequests";
DROP POLICY IF EXISTS delete_web_link_queue ON "WebLinkRequests";
CREATE POLICY read_web_link_queue ON "WebLinkRequests" FOR SELECT TO tailorfolio_worker
    USING (true);
CREATE POLICY promote_web_link_queue ON "WebLinkRequests" FOR UPDATE TO tailorfolio_worker
    USING ("Pending")
    WITH CHECK (NOT "Pending" AND "DetailUntil" > statement_timestamp() AND EXISTS (
        SELECT FROM public.worker_measurement_links link
        WHERE link."WorkspaceId" = "WebLinkRequests"."WorkspaceId"
            AND link."Distribution" = "WebLinkRequests"."Distribution"
            AND link."Occurrence" = "WebLinkRequests"."Occurrence"
            AND link."Revision" = "WebLinkRequests"."Revision"
            AND link."PolicyVersion" = "WebLinkRequests"."PolicyVersion"
            AND link."CollectionVersion" = "WebLinkRequests"."CollectionVersion"
            AND link."ExpiresAt" >= "WebLinkRequests"."AggregateUntil"));
CREATE POLICY delete_web_link_queue ON "WebLinkRequests" FOR DELETE TO tailorfolio_worker
    USING ("Pending" OR "DetailUntil" <= statement_timestamp());

-- Classification history follows the underlying observation's detail lifetime through its foreign key.
REVOKE ALL ON "EngagementDecisions" FROM tailorfolio_worker;
GRANT SELECT ("WorkspaceId", "Distribution", "Navigation", "Occurrence", "Intent", "RuleVersion"),
    INSERT ON "EngagementDecisions" TO tailorfolio_worker;
DROP POLICY IF EXISTS read_engagement_decision_keys ON "EngagementDecisions";
DROP POLICY IF EXISTS classify_retained_observation ON "EngagementDecisions";
CREATE POLICY read_engagement_decision_keys ON "EngagementDecisions" FOR SELECT TO tailorfolio_worker
    USING (true);
CREATE POLICY classify_retained_observation ON "EngagementDecisions" FOR INSERT TO tailorfolio_worker
    WITH CHECK (
        ("Navigation" IS NOT NULL AND EXISTS (
            SELECT FROM public."WebPageRequests" request
            WHERE request."WorkspaceId" = "EngagementDecisions"."WorkspaceId"
                AND request."Distribution" = "EngagementDecisions"."Distribution"
                AND request."Navigation" = "EngagementDecisions"."Navigation"
                AND request."ObservedAt" <= "EngagementDecisions"."DecidedAt"
                AND request."DetailUntil" > statement_timestamp()))
        OR ("Intent" IS NOT NULL AND EXISTS (
            SELECT FROM public."WebLinkRequests" request
            WHERE request."WorkspaceId" = "EngagementDecisions"."WorkspaceId"
                AND request."Distribution" = "EngagementDecisions"."Distribution"
                AND request."Occurrence" = "EngagementDecisions"."Occurrence"
                AND request."Intent" = "EngagementDecisions"."Intent"
                AND NOT request."Pending" AND request."ObservedAt" <= "EngagementDecisions"."DecidedAt"
                AND request."DetailUntil" > statement_timestamp()))
    );

REVOKE ALL ON "PdfViewerRequests" FROM tailorfolio_worker;
GRANT SELECT ("DetailUntil"), DELETE ON "PdfViewerRequests" TO tailorfolio_worker;
DROP POLICY IF EXISTS expire_viewer_requests ON "PdfViewerRequests";
CREATE POLICY expire_viewer_requests ON "PdfViewerRequests" TO tailorfolio_worker
    USING ("DetailUntil" <= statement_timestamp());

REVOKE ALL ON "PdfDownloadRequests" FROM tailorfolio_worker;
GRANT SELECT ("DetailUntil"), DELETE ON "PdfDownloadRequests" TO tailorfolio_worker;
DROP POLICY IF EXISTS expire_download_requests ON "PdfDownloadRequests";
CREATE POLICY expire_download_requests ON "PdfDownloadRequests" TO tailorfolio_worker
    USING ("DetailUntil" <= statement_timestamp());

-- Only this administrator-owned projection crosses RLS for discovery. No payloads or lease tokens.
CREATE OR REPLACE VIEW public.worker_schedule WITH (security_barrier=true) AS
SELECT r."Actor", e."WorkspaceId" AS "Workspace", r."Client", e."At",
       COALESCE(w."State", 'pending') AS "State",
       CASE WHEN w."State" = 'running' THEN w."Expires" ELSE COALESCE(w."Available", e."At") END AS "Due"
FROM public."Events" e JOIN public."Receipts" r USING ("WorkspaceId","Id")
LEFT JOIN public."Work" w USING ("WorkspaceId","Id","Kind")
WHERE e."Kind" = 'print-defaults' AND w."State" IS DISTINCT FROM 'ready';
REVOKE ALL ON public.worker_schedule FROM PUBLIC;
GRANT SELECT ON public.worker_schedule TO tailorfolio_worker;
-- Cleanup needs only final decisions, never credentials or object contents.
CREATE OR REPLACE VIEW public.worker_finished WITH (security_barrier=true) AS
SELECT "Id", "Result" FROM public."Work"
WHERE "Kind" = 'print-defaults' AND "State" IN ('ready', 'failed');
REVOKE ALL ON public.worker_finished FROM PUBLIC;
GRANT SELECT ON public.worker_finished TO tailorfolio_worker;
COMMIT;
