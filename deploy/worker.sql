-- Run once as the migration administrator. Peer authentication binds the Unix account.
BEGIN;
CREATE ROLE tailorfolio_worker LOGIN;
DO $$ BEGIN EXECUTE format('GRANT CONNECT ON DATABASE %I TO tailorfolio_worker', current_database()); END $$;
GRANT USAGE ON SCHEMA public TO tailorfolio_worker;
GRANT SELECT ON "Defaults", "Workspaces", "Receipts", "Events" TO tailorfolio_worker;
GRANT SELECT ("Id", "EmailConfirmed", "LockoutEnd"), UPDATE ("Id") ON "AspNetUsers" TO tailorfolio_worker;
GRANT SELECT, UPDATE ("UserId") ON "AspNetUserRoles" TO tailorfolio_worker;
GRANT SELECT, INSERT, UPDATE ON "Work" TO tailorfolio_worker;

-- Only this administrator-owned projection crosses RLS for discovery. No payloads or lease tokens.
CREATE VIEW worker_schedule WITH (security_barrier=true) AS
SELECT r."Actor", e."WorkspaceId" AS "Workspace", r."Client", e."At",
       COALESCE(w."State", 'pending') AS "State",
       CASE WHEN w."State" = 'running' THEN w."Expires" ELSE COALESCE(w."Available", e."At") END AS "Due"
FROM public."Events" e JOIN public."Receipts" r USING ("WorkspaceId","Id")
LEFT JOIN public."Work" w USING ("WorkspaceId","Id","Kind")
WHERE e."Kind" = 'print-defaults' AND w."State" IS DISTINCT FROM 'ready';
REVOKE ALL ON worker_schedule FROM PUBLIC;
GRANT SELECT ON worker_schedule TO tailorfolio_worker;
-- Cleanup needs only final decisions, never credentials or object contents.
CREATE VIEW worker_finished WITH (security_barrier=true) AS
SELECT "Id", "Result" FROM public."Work"
WHERE "Kind" = 'print-defaults' AND "State" IN ('ready', 'failed');
REVOKE ALL ON worker_finished FROM PUBLIC;
GRANT SELECT ON worker_finished TO tailorfolio_worker;
COMMIT;
