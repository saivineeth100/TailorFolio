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
        AND relname IN ('worker_schedule', 'worker_finished')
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
GRANT SELECT ("DetailUntil"), DELETE ON "WebPageRequests" TO tailorfolio_worker;
DROP POLICY IF EXISTS expire_page_requests ON "WebPageRequests";
CREATE POLICY expire_page_requests ON "WebPageRequests" TO tailorfolio_worker
    USING ("DetailUntil" <= statement_timestamp());

REVOKE ALL ON "WebLinkRequests" FROM tailorfolio_worker;
GRANT SELECT ("DetailUntil"), DELETE ON "WebLinkRequests" TO tailorfolio_worker;
DROP POLICY IF EXISTS expire_web_link_requests ON "WebLinkRequests";
CREATE POLICY expire_web_link_requests ON "WebLinkRequests" TO tailorfolio_worker
    USING ("DetailUntil" <= statement_timestamp());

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
