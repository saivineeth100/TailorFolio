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
        'public."Drafts"'::regclass, 'public."DraftFields"'::regclass
    ] LOOP
        IF NOT has_table_privilege(target, 'SELECT')
            OR NOT has_table_privilege(target, 'INSERT')
            OR NOT row_security_active(target)
            OR NOT (SELECT relforcerowsecurity FROM pg_class WHERE oid = target)
        THEN
            RAISE EXCEPTION 'Check API grants and forced workspace isolation on %', target;
        END IF;
    END LOOP;
    IF NOT has_column_privilege('public."ClientGrants"', 'Revoked', 'UPDATE')
        OR NOT has_column_privilege('public."ClientGrants"', 'Version', 'UPDATE') THEN
        RAISE EXCEPTION 'Missing grant revocation privileges';
    END IF;
END $$;
ROLLBACK;
