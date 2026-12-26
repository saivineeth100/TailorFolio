-- Seed API privileges on every release, including when both contexts are current.
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO tailorfolio_api;
GRANT SELECT ON built_in_components TO tailorfolio_api;
GRANT SELECT ON "AspNetRoles" TO tailorfolio_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON "AspNetUsers", "AspNetUserRoles", "Sessions" TO tailorfolio_api;
GRANT SELECT, INSERT ON "Workspaces" TO tailorfolio_api;
GRANT INSERT ON "RoleChanges" TO tailorfolio_api;
GRANT SELECT, INSERT, UPDATE ON "Defaults" TO tailorfolio_api;
GRANT SELECT, INSERT ON "Receipts" TO tailorfolio_api;
GRANT SELECT, INSERT ON "ProfileRecords", "ProfileVersions", "ProfileFields" TO tailorfolio_api;
GRANT SELECT, INSERT ON "JobVersions", "EvidenceVersions", "VocabularyVersions", "TagTerms", "TagLinks" TO tailorfolio_api;
GRANT SELECT, INSERT, UPDATE ("Revoked", "Version") ON "ClientGrants" TO tailorfolio_api;
GRANT SELECT, INSERT ON "Drafts", "DraftFields", "WordingOptions" TO tailorfolio_api;
REVOKE UPDATE, DELETE ON "CustomComponentVersions", "DraftDesignVersions", "DraftPlacements", "DesignLibraryVersions" FROM tailorfolio_api;
GRANT SELECT, INSERT ON "CustomComponentVersions", "DraftDesignVersions", "DraftPlacements", "DesignLibraryVersions" TO tailorfolio_api;
GRANT UPDATE ("Version", "Pinned", "Preferred", "Excluded", "DesignVersion") ON "Drafts" TO tailorfolio_api;
GRANT UPDATE ("SourceVersion", "Replacement", "Hidden", "Locked", "Position") ON "DraftFields" TO tailorfolio_api;
GRANT INSERT ON "Events", "Audits" TO tailorfolio_api;
