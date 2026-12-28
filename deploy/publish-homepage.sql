-- Run as the deployment database operator after reviewing the frozen recipient bundle.
\set ON_ERROR_STOP on
BEGIN;
SELECT set_config('app.owner_id', :'owner_id', true);
WITH published AS (
    INSERT INTO "PublishedResume" ("Id", "Bundle", "RevisionId", "PublicationId")
    SELECT 1, revision."Bundle", revision."Id", gen_random_uuid()
    FROM "ResumeRevisions" revision
    JOIN "Workspaces" workspace ON workspace."Id" = revision."WorkspaceId"
    WHERE workspace."OwnerId" = :'owner_id'
      AND workspace."OwnerId" <> 'e7c502a9-33d0-4c7d-b738-bfae18fd9981'
      AND revision."Id" = :'revision_id'::uuid
      AND revision."Bundle"->>'formatVersion' = '1'
    ON CONFLICT ("Id") DO UPDATE SET "Bundle" = EXCLUDED."Bundle",
        "RevisionId" = EXCLUDED."RevisionId", "PublicationId" = EXCLUDED."PublicationId"
    RETURNING 1
)
SELECT count(*) = 1 AS published FROM published \gset
\if :published
    COMMIT;
\else
    ROLLBACK;
    \echo 'No eligible frozen revision matched the requested owner and revision ID.'
    -- Fail the operator command when the current publication was left untouched.
    DO $$ BEGIN RAISE EXCEPTION 'Homepage publication failed'; END $$;
\endif
