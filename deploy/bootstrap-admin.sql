-- Run once through psql as the deployment operator with -v account_id=<verified user id>.
\set ON_ERROR_STOP on
BEGIN;
LOCK TABLE "AspNetUserRoles" IN SHARE ROW EXCLUSIVE MODE;
WITH granted AS (
    INSERT INTO "AspNetUserRoles" ("UserId", "RoleId")
    SELECT "Id", 'Admin' FROM "AspNetUsers"
    WHERE "Id" = :'account_id' AND "EmailConfirmed"
      AND "Id" <> 'e7c502a9-33d0-4c7d-b738-bfae18fd9981'
      AND ("LockoutEnd" IS NULL OR "LockoutEnd" <= now())
      AND NOT EXISTS (SELECT FROM "AspNetUserRoles" WHERE "RoleId" = 'Admin')
    RETURNING "UserId"
)
INSERT INTO "RoleChanges" ("Id", "Actor", "Target", "Role", "Assign", "Allowed", "At")
SELECT gen_random_uuid(), session_user, :'account_id', 'Admin', true, EXISTS (SELECT FROM granted), now()
RETURNING "Allowed";
COMMIT;
