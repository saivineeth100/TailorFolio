-- Run with the API peer identity before switching releases. Never read owner data.
BEGIN READ ONLY;
DO $$
DECLARE
    target regclass;
BEGIN
    FOREACH target IN ARRAY ARRAY[
        'public."ProfileRecords"'::regclass, 'public."ProfileVersions"'::regclass,
        'public."ProfileFields"'::regclass, 'public."JobVersions"'::regclass,
        'public."EvidenceVersions"'::regclass, 'public."VocabularyVersions"'::regclass,
        'public."TagTerms"'::regclass, 'public."TagLinks"'::regclass, 'public."ClientGrants"'::regclass,
        'public."Drafts"'::regclass, 'public."DraftFields"'::regclass, 'public."WordingOptions"'::regclass,
        'public."DraftProposals"'::regclass,
        'public."CustomComponentVersions"'::regclass, 'public."DraftDesignVersions"'::regclass,
        'public."DraftPlacements"'::regclass, 'public."DesignLibraryVersions"'::regclass,
        'public."ResumeRevisions"'::regclass, 'public."RevisionSources"'::regclass
    ] LOOP
        IF NOT has_table_privilege(target, 'SELECT')
            OR NOT has_table_privilege(target, 'INSERT')
            OR NOT row_security_active(target)
            OR NOT (SELECT relforcerowsecurity FROM pg_class WHERE oid = target)
        THEN
            RAISE EXCEPTION 'Check API grants and forced workspace isolation on %', target;
        END IF;
    END LOOP;
    FOREACH target IN ARRAY ARRAY[
        'public."CustomComponentVersions"'::regclass, 'public."DraftDesignVersions"'::regclass,
        'public."DraftPlacements"'::regclass, 'public."DesignLibraryVersions"'::regclass,
        'public."ResumeRevisions"'::regclass, 'public."RevisionSources"'::regclass
    ] LOOP
        IF has_any_column_privilege(target, 'UPDATE') OR has_table_privilege(target, 'DELETE') THEN
            RAISE EXCEPTION 'Check append-only resume privileges on %', target;
        END IF;
    END LOOP;
    target := 'public."DraftProposals"'::regclass;
    IF NOT has_column_privilege(target, 'State', 'UPDATE')
        OR NOT has_column_privilege(target, 'AppliedVersion', 'UPDATE')
        OR NOT has_column_privilege(target, 'PreviousReplacement', 'UPDATE')
        OR has_column_privilege(target, 'Text', 'UPDATE')
        OR has_table_privilege(target, 'UPDATE')
        OR has_table_privilege(target, 'DELETE') THEN
        RAISE EXCEPTION 'Check draft proposal decision privileges';
    END IF;
    target := 'public."ResumeDistributions"'::regclass;
    IF NOT has_table_privilege(target, 'SELECT') OR NOT has_table_privilege(target, 'INSERT')
        OR NOT has_column_privilege(target, 'RevokedAt', 'UPDATE')
        OR NOT has_column_privilege(target, 'PdfJob', 'UPDATE')
        OR NOT has_column_privilege(target, 'PdfReady', 'UPDATE')
        OR has_table_privilege(target, 'UPDATE')
        OR has_table_privilege(target, 'DELETE') OR NOT row_security_active(target)
        OR NOT (SELECT relforcerowsecurity FROM pg_class WHERE oid = target)
    THEN
        RAISE EXCEPTION 'Check distribution grants and forced isolation';
    END IF;
    target := 'public."DistributionLinks"'::regclass;
    IF NOT has_table_privilege(target, 'SELECT') OR NOT has_table_privilege(target, 'INSERT')
        OR NOT has_column_privilege(target, 'Disabled', 'UPDATE')
        OR has_column_privilege(target, 'Destination', 'UPDATE')
        OR has_table_privilege(target, 'UPDATE') OR has_table_privilege(target, 'DELETE')
        OR NOT row_security_active(target)
        OR NOT (SELECT relforcerowsecurity FROM pg_class WHERE oid = target)
    THEN
        RAISE EXCEPTION 'Check distribution link grants and forced isolation';
    END IF;
    target := 'public."PublishedResume"'::regclass;
    IF NOT has_function_privilege('public.publish_homepage(uuid,uuid,uuid,uuid)', 'EXECUTE') THEN
        RAISE EXCEPTION 'Missing homepage publication grant';
    END IF;
    IF NOT has_table_privilege(target, 'SELECT')
        OR has_any_column_privilege(target, 'INSERT')
        OR has_any_column_privilege(target, 'UPDATE')
        OR has_table_privilege(target, 'DELETE') THEN
        RAISE EXCEPTION 'Check read-only homepage publication privileges';
    END IF;
    IF NOT has_column_privilege('public."ClientGrants"', 'Revoked', 'UPDATE')
        OR NOT has_column_privilege('public."ClientGrants"', 'Version', 'UPDATE') THEN
        RAISE EXCEPTION 'Missing grant revocation privileges';
    END IF;
    IF EXISTS (
        SELECT 1 FROM (VALUES
            ('public."Drafts"', 'Version'), ('public."Drafts"', 'Pinned'),
            ('public."Drafts"', 'Preferred'), ('public."Drafts"', 'Excluded'), ('public."Drafts"', 'DesignVersion'),
            ('public."DraftFields"', 'SourceVersion'), ('public."DraftFields"', 'Replacement'),
            ('public."DraftFields"', 'Hidden'), ('public."DraftFields"', 'Locked'), ('public."DraftFields"', 'Position')
        ) AS draft_permissions(table_name, column_name)
        WHERE NOT has_column_privilege(table_name, column_name, 'UPDATE')
    ) THEN
        RAISE EXCEPTION 'Missing draft editing privileges';
    END IF;
END $$;
ROLLBACK;
