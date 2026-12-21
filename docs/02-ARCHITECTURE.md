# TailorFolio
## 02 - System architecture

**Design proposal 1.0 - 19 December 2026 - Based on 01-PRODUCT.md, draft 1.1**

The [roadmap](05-ROADMAP.md#2-coding-standards-and-first-task) replaces the original stack recommendation with ASP.NET Core and Angular.

**Original recommendation.** Use one TypeScript application with clearly separated modules, a PostgreSQL database, private file storage and isolated background workers. The web editor and Model Context Protocol (MCP) server call the same application operations. A public delivery service reads only the specific materials approved for distribution.

The most important boundary lies between **facts**, **wording** and **what was sent**. If Mira rewrites a project for a leadership role, only that resume changes. If she corrects a metric, affected drafts offer a review. If she has already sent a PDF, TailorFolio can still tell her precisely which figure appeared in that file.

This design covers the full product, including private profile entry, design tools, matching, MCP, web sharing, hosted PDFs, downloaded files and analytics. It proposes implementation choices for review. The examples describe expected behavior. Implementation and runtime testing are still pending.

### Reading guide

| Need | Start here |
|---|---|
| Understand the system and technology choices | [1. Runtime](#1-runtime), [2. Stack](#2-stack) |
| Design the database and isolation rules | [3. Ownership](#3-ownership), [4. Data model](#4-data-model) |
| Implement tailoring without changing master data | [5. Editing](#5-editing), [6. Matching](#6-matching), [7. Worked example](#7-worked-example) |
| Connect the editor, AI and MCP | [8. Application contracts](#8-application-contracts), [9. Concurrency](#9-concurrency) |
| Generate and distribute documents | [10. Rendering](#10-rendering), [11. Sharing](#11-sharing), [12. Analytics](#12-analytics) |
| Operate and verify the system | [13. Operations](#13-operations), [14. Verification](#14-verification), [15. Decisions](#15-decisions), [References](#references) |

## 1. Runtime

### 1.1 Deployment boundaries

The owner API, MCP adapter and public routes share one ASP.NET Core process. The diagram shows logical access boundaries within that host. Keep the business rules in one codebase. Run separate processes wherever a failure or a permission difference matters. For example, a browser rendering a long PDF must have neither access to an applicant's complete profile nor the ability to exhaust all editor connections.

```mermaid
flowchart TD
    A["Owner in editor"] --> B["Web application"]
    C["Authorized AI client"] --> D["MCP adapter"]
    B --> E["Application services"]
    D --> E
    E --> F["Private PostgreSQL tables"]
    E --> G["Durable job queue"]
    G --> H["AI worker"]
    G --> I["PDF worker"]
    H --> J["Approved model provider"]
    H --> E
    E --> Q
    I --> K["Private artifact store"]
    E --> L["Approved delivery records"]
    M["Recipient"] --> N["Public delivery service"]
    N --> L
    N --> K
    N --> O["Optional event intake"]
    O --> P["Analytics worker"]
    P --> Q["Owner reports"]
```

The queue and delivery records are separate sets of PostgreSQL tables. The diagram shows who may access them. The application API reads owner reports through an authorized workspace query. The PDF worker receives a prepared rendering package from a job-specific broker. The public service streams only the approved objects associated with a currently valid request. An AI worker returns a proposed change through application services.

| Runtime | Responsibility | Failure boundary |
|---|---|---|
| Web application | Profile forms, design studio, editor, owner preview and reports | A failed AI call leaves the manual editor usable |
| Application API and MCP adapter | Authenticate callers, parse requests and run the same domain operations | MCP requests have separate rate limits. They cannot reserve the entire editor connection pool |
| Public delivery service | Resolve share access, serve approved content, resolve tracked destinations and accept optional signals | Recipient traffic uses a separate connection budget and restricted database role |
| Job coordinator | Dispatch jobs, enforce retry limits, record progress and recover expired leases | A failed job does not roll back a saved draft |
| AI worker | Prepare permitted inputs, call the provider and validate structured suggestions | No publishing credentials or profile write access |
| PDF worker | Render an approved package in an isolated browser and upload a staged artifact | No direct profile queries, model credentials or arbitrary external access |
| Analytics worker | Classify events and maintain revisable counts | Delays show as stale reports. Sharing continues when analytics is unavailable |

### 1.2 Module ownership

Within the API, give each module one owner for writes. Other modules call its operations or consume deliberate read models. Transactions may span modules in the same database when a user action must succeed or fail together.

| Module | Owns | Boundary to enforce |
|---|---|---|
| Identity and access | Accounts, workspace ownership, grants, purpose checks and policy changes | Derive the actor from verified authentication |
| Profile | Professional records, versions, visibility, relationships and tag vocabulary | Only explicit profile operations may change source facts |
| Applications and matching | Job descriptions, interpreted filters, eligible evidence and selection reasons | Job text can request evidence. It cannot supply a career fact |
| Resume editing | Forks, bindings, wording, locks, comparisons and conflict resolution | Every edit targets one draft |
| Design registry | Versioned component definitions, themes, layout templates and assets | Saved templates carry field rules without personal values |
| Composition | Resolve a document, check field policies, produce private and recipient views | Does not fetch a newer source while rendering |
| Publication | Revision creation, artifact lifecycle, sharing, withdrawal and link records | A distribution targets one immutable revision |
| Analytics | Collection eligibility, raw observations, classifications and aggregates | Tracking can stop independently of access |
| Operations | Job leasing, retry receipts, audit events and deletion workflows | A retry must preserve the original intent and permissions |

Place shared schemas, composition and application logic in separate packages. Enforce dependency direction in CI. The renderer accepts plain data. It cannot import a database client. Both the HTTP and MCP adapters depend on application services. Neither adapter imports the other.

## 2. Stack

| Area | Recommendation | Tradeoff and validation |
|---|---|---|
| Editor | React, Next.js and TypeScript. Accessible form controls, a command-based editor and local undo history | Browser state must recover cleanly from rejected saves. Test phone interaction, keyboard movement and two-tab editing |
| API | Node.js with Fastify, runtime schema validation and generated OpenAPI descriptions | Shared TypeScript types help development. Validate all external inputs and model outputs at runtime |
| Storage | Managed PostgreSQL with versioned SQL migrations and typed queries through Drizzle or equivalent | Model relations and constraints in SQL. Keep flexible document trees in validated JSONB. Measure large profile queries before adding another datastore |
| Matching | PostgreSQL text search, approved aliases, relational filters and evidence ranking | Evaluate semantic retrieval against a labeled fixture set. Add embeddings only if they improve recall without cross-scope leakage |
| Job queue | PostgreSQL jobs and transactional outbox with leased workers | Reduces separate services. If worker contention affects interactive queries, move dispatch to a managed queue while preserving receipts |
| Files | Private S3-compatible storage, versioned object keys and lifecycle rules | Deletion and revocation require an inventory of every derived artifact |
| PDF | Shared React components, print CSS and pinned Playwright/Chromium worker image [1] | Browser jobs need memory and fonts. Validate text extraction, color, Unicode, reading order and page breaks independently |
| Identity | Managed OpenID Connect for owner sign-in, server-side sessions and a compatible OAuth authorization service for remote MCP [2] | Verify provider support for the selected MCP client flow and resource-specific tokens before committing |
| Hosting | Containerized services in one selected region, database recovery enabled, separately scaled workers | A single region reduces operational burden and leaves a regional outage risk. Select recovery targets and region with the owner |

**Cost model.** Keep ordinary reads and writes in PostgreSQL and store binary files outside it. Reuse an existing artifact only for an identical delivery request. Meter model input and output, render seconds, stored byte-months, transferred bytes and event volume separately. Compare providers using the same measured workload. There is no substantiated monthly price or capacity estimate yet.

**Service split criteria.** Separate a module into an independent service when evidence shows a distinct access boundary, scaling pattern or deployment need. High PDF concurrency is already a reason to isolate rendering. A growing number of resume sections alone does not justify more databases or network calls.

## 3. Ownership

### 3.1 Request identity

A personal workspace has one owner under proposed decision D01. Each operation receives a server-built context containing workspace, actor, client, authorization grant if delegated, permitted actions, purpose, policy version and request ID. A path parameter can select a resource only after access checks. It never establishes ownership.

Use a server-side session for the web editor. Protect state-changing browser requests against cross-site submission. For remote MCP, validate the token with the configured authorization service, including its issuer, intended resource, expiry and granted scope. Check the live grant for revocation and resource restrictions on every operation. Never forward an MCP token to an AI provider or another service [2-4].

Enforce the same application policy for the web API and MCP. Resolve the active user, client and workspace from verified identity and grant records. For MCP, intersect the user's current permissions with the token scopes and the live grant. Deny by default if any check fails or cannot be made. Apply the [tool and resource permissions](04-INTEGRATIONS.md#41-catalog-mapped-to-application-operations) before retrieval, before committing writes and before releasing results. A change to the user's access takes effect even if the client token remains valid.

### 3.2 Capability matrix

| Principal | Permitted reads | Permitted writes | Explicit exclusions |
|---|---|---|---|
| Owner | Own profile, designs, drafts, historical revisions and reports | Deliberate updates, exports, publishing, withdrawal, consent and deletion actions | Other workspaces |
| Platform `Admin` | Account identifiers, display names, status and assigned roles | Assign and revoke approved roles | Credentials, impersonation and other owners' private content |
| Draft-only MCP client | Granted records and fields, permitted designs and filtered draft views | Create private forks, arrange unlocked items or request suggestions only as individually granted | Notes, manual-only content, final wording, master changes, global options, distribution and reports |
| AI provider | Minimal job requirements and explicitly eligible source excerpts for this request | Structured response returned to the caller | Database, full draft, private filenames, share links and tool credentials |
| PDF worker | One prepared document and its approved assets | Upload only to its job's staging location | Profile, job text, notes and other artifacts |
| Recipient | One active distribution and its permitted assets | Optional activity signals under collection policy | Drafts, source IDs, matching reasons and other shares |
| Analytics worker | Minimal observed events, policy status and opaque distribution references | Classification results and aggregates | Profile facts, draft text and credential data |

A publishing grant, if offered, authorizes a distinct operation for an identified revision, channel and tracking preference. A client cannot upgrade its own permissions. A draft-only request containing instructions to publish still produces a private draft.

### 3.3 Isolation in depth

1. Verify the actor, action, resource ownership and purpose before retrieving fields. Deny unmatched operations. Enforce this again at field serialization, including search snippets, counts, previews, exports and status responses.
2. Put a workspace key on every tenant-owned row. Use composite foreign keys so a valid record ID in one workspace cannot be attached to another workspace's draft.
3. Apply PostgreSQL row-level security to tenant tables. Use a runtime role that does not own the tables and lacks bypass privileges. Set request identity within the transaction, clear it on exit and test pooled connections with alternating accounts. Table owners and privileged roles need separate handling [5].
4. Use a restricted public schema containing only access state, opaque object references and approved link destinations. Give delivery code no read permission on source or private snapshot tables.
5. Keep sensitive content out of logs. Omit raw share secrets, full URLs, access tokens, job descriptions, resume text and AI prompts. Record a request ID, action, actor reference, outcome and error category.

An owner may include a manual-only field in a resume. The application can preserve and print it while showing a delegated assistant only a permitted projection. If the assistant must inspect a partial view, return a coverage warning without a private excerpt. A full private preview opens in the owner's authenticated editor.

### 3.4 Page and API access

Apply the [PR-17 access table](01-PRODUCT.md#pr-17-accessibility-privacy-and-failure-handling) to every entry point. Use the Angular and ASP.NET Core Identity stack selected in the roadmap.

1. **Editor routes.** Put private pages under a guarded Angular parent. Check the server session before activating child and lazy-loaded routes or loading private data. Serve the public resume at `/`. Within the private app, check owner access separately for `/admin/editor/`. Require the server's current admin decision for `/admin/` and every management page, including `/admin/users`. Keep private content hidden while checks are pending or unavailable. Only return from sign-in to a validated local route and recheck access there.
2. **Server enforcement.** Require authentication by default with an ASP.NET Core fallback policy. Explicitly allow only documented anonymous endpoints. Enforce current role, workspace, action and resource checks as applicable on every request, including direct file access. Apply section 8.3 status codes to API calls without redirecting them to HTML. Keep recipient access and link validation under section 11.2 and delegated access under section 3.1.
3. **Session lifecycle.** Use secure, HttpOnly session cookies with appropriate SameSite and anti-forgery protection. Invalidate the session on sign-out. On expiry, stop private requests and hide content. Keep unsaved edits isolated until the same owner reauthenticates. Clear private state on logout, account switch or lost access. Prevent caching of private responses and recheck access when restoring a page from browser history.
4. **Administration.** Require a valid editor session and current `Admin` membership on every management read and write. Recheck stored membership so revocation takes effect on the next request even with an older cookie. Workspace ownership, other roles and delegated grants confer no admin rights. Evaluate additional roles against their own explicit permissions.
5. **Role changes.** Assign `User` server-side at registration. Prevent self-promotion through registration or profile updates. Provision the first admin through an audited deployment operation on a verified account. Validate role assignments, protect the last active admin even under concurrent changes, and audit actor, target, role, time and outcome without private content.

**Internal rendering.** Keep the print worker's entry point separate from browser routes. Authorize only the assigned job and its prepared assets. A public viewer link, an editor URL or an ordinary signed-in session cannot authorize the worker route.

## 4. Data model

### 4.1 Keys and source history

The tables below describe logical relationships. Every tenant key is scoped by workspace. Identifiers are stable across text changes. Version rows are append-only during normal editing. Administrative erasure follows section 13. Treat full record payloads, field versions and snapshot contents as private data.

| Table or family | Important fields and constraints |
|---|---|
| users, workspaces | User identity subject, workspace ID, owner ID, policy version and lifecycle state |
| grants, grant_resources | Owner, client, allowed operations, resource and field restrictions, expiry, revocation time and grant version |
| profiles, records | Profile ID, record ID, kind, current version and lifecycle state. Kinds include employment, achievement, project, contribution, certificate, education, skill and custom entry |
| record_versions | Unique record ID plus version, author, timestamp, schema version and validated values. Store partial dates with precision and distinguish ongoing from unknown |
| field_definitions, field_rules | Stable field key, value type, factual or descriptive class, default visibility and permitted purposes. Owner restrictions can narrow the policy |
| record_edges | From record, relation, to record and version or validity interval. Validate allowed relationship kinds and workspace ownership |
| tags, aliases, record_tags | Canonical term, normalized alias, owner or AI origin, approval status and target record or field. Prevent ambiguous automatic alias merges |
| evidence_fields | Source record and field, source version, setting, contribution, applicable dates, measurement unit and eligibility. Index frequently filtered attributes |
| jobs, applications | Private job description version, company, role, application date and internal label. One application can have several resume forks and distributions |
| job_preferences | Application, record, optional field, pin or exclude decision and version. A conflicting exclusion wins pending review |
| private_notes, evidence_assets | Private records and object references. Exclude from ordinary matching and rendering queries entirely |

Store goals and explanatory language separately from factual attributes. For C1, model issuance, expiry type, expiry date, renewal and verification evidence independently. A missing expiry is unknown unless the owner records an explicit non-expiring credential. Derive time-dependent status for a specified date. Preserve the date used in a saved match or review.

### 4.2 Draft, design and publication records

| Table or family | Important fields and constraints |
|---|---|
| resumes | Resume ID, application, optional parent, starting revision, current draft version, selected design versions and update timestamp |
| draft_items | Stable item ID, resume ID, source record or local item, selected fields, order and inclusion. A local item is never promoted to the profile implicitly |
| field_bindings | Resume, item, field key, accepted source version, expected value type and last reviewed state. A bullet uses its own ID |
| field_edits | Resume, item, field key and scope. Store optional replacement, visibility choice, AI lock, author, edit version and review state |
| placements | Stable placement ID, item, role in the layout and optional local caption. Keep a mapping when a template changes |
| wording_options, option_sources | Label, target field type, text, owner, option version and all supporting record versions. Copy on application |
| suggestions, suggestion_sources | Proposal ID, target, source references, starting draft version, grant and policy versions, decision and expiry |
| components, themes, templates, assets | Stable identities with immutable versions, supported schemas, dependency references, ownership and availability |
| revisions | Unique resume ID plus revision number, source draft version, private restoration data, resolved content, design and renderer versions, asset manifest and creation date |
| revision_sources | Private reverse index from record version to revision and field. Supports impact review and erasure without exposing source IDs |
| distributions | Revision ID, channel, owner label, access state, tracking state, expiry, revocation and protected share reference |
| artifacts, tracked_links | Stored object reference, artifact state and delivery settings. Link records identify distribution, placement, occurrence and an approved destination |
| events, classifications, aggregates | Stable event ID, time, type and minimal context. Store classification version separately from measured events |
| operation_receipts, outbox, work_items, audit_events | Request identity, payload fingerprint, intended action, resource reference, status, attempts, lease and minimal outcome |

**Important constraints.** Scope a field edit either to the shared resume field or to one permitted placement. Enforce a single shared row per field with a partial unique index and a separate unique index for placement edits. A nullable placement ID alone is insufficient to express this rule reliably. Reject edits referencing another resume's placement. Prevent assigning descriptive replacements to protected factual fields in application policy and at the database write boundary.

**Indexes to test.** Start with workspace plus record kind and lifecycle state, record edges in both directions, canonical tag plus record, full-text search over eligible excerpts, item by source record, pending suggestions by source version, revision sources by record, active share lookup by opaque token digest, event time by distribution and placement, and ready jobs by next attempt time. Verify query plans with realistic profiles before adding more.

### 4.3 What a revision freezes

Keep three representations separate.

| Representation | Contents | Who can read it |
|---|---|---|
| Restoration data | Accepted source references, local edits, hidden wording, placement state, locks and versioned design choices | Authorized owner editing or restoring |
| Recipient document | Only reviewed visible text, permitted assets, style values, layout instructions and logical destinations | Composition and controlled rendering |
| Distribution output | Approved web or PDF artifact with the specific link choices for this copy | Recipient through the relevant access path |

A recipient page never downloads the restoration data. Hiding private text with CSS would still deliver it. Build the recipient document by selecting allowed fields on the server, then inspect the final HTML, accessible text, metadata, PDF annotations and upload filenames for leakage.

## 5. Editing

### 5.1 Resolve a field without mutating its source

A draft binds a source field to the version the user accepted. Updating the master creates a new version and marks affected bindings for review. Opening a draft never refreshes a value silently. If a change touches only an unrelated field, compare the bound field's value and supporting facts before raising a conflict.

For each field, enforce the current access policy and check that the selected item still exists. Omit excluded items and hidden fields. For a permitted visible field use, in order, the explicitly selected placement caption, the resume-specific replacement, then the accepted source value. A missing binding raises a review issue. Preserve intentional empty states separately from a missing record.

| Owner action | State change | Invariant |
|---|---|---|
| Edit project description | Set the replacement for this resume, item and field | P1 in the profile and other forks remains unchanged |
| Hide certificate description | Set visibility to hidden, retaining replacement and lock | Showing it again recovers the text |
| Reset one bullet | Show accepted source and any newer candidate, then clear just the chosen replacement | Neighboring bullets, link labels, locks and placement settings remain intact |
| Lock approved text | Block automated regeneration and automated replacement for that scope | A deliberate manual change remains possible |
| Switch template | Remap stable items and placement purposes. Surface unmatched items and captions for review | Neither old edits nor hidden text are discarded |
| Save a wording option | Save a named copy and its supporting versions separately | No source write. Applying an option creates an independent local edit |
| Fork an existing draft | Copy bindings, edits, locks and design references into new IDs with consistent remapping | No inherited share secrets, distribution records, pending suggestions or analytics |
| Restore a revision | Create a new draft from the private restoration data and recheck current permissions | The original revision and delivered copies remain unchanged |

A saved option can depend on more than one achievement. If any supporting fact changes, mark the option for review before reuse. Editing the option later cannot update existing forks. A template contains structural binding rules only. Saving it must strip example personal values, pending edits, application labels and distribution references.

### 5.2 Corrections and comparison

When an owner changes a master fact, show which drafts and active distributions depend on it before saving. Write the new version and an impact event together. The worker can prepare the review list asynchronously. The publish operation checks the live source versions itself so a slow worker cannot miss a conflict.

For an overlapping change show the previously accepted source, the new source and the resume wording. Offer **Use updated source**, **Keep accurate local wording** or **Edit wording**. Protected facts must use an accepted source value. A descriptive sentence containing a changed metric needs review even when the metric lives in a separate record. Retain the previous value in historical snapshots until any explicit erasure.

Private drafts can retain unresolved conflicts. A new distribution requires valid bindings, approved facts and a completed review of material conflicts. The owner can still view exactly what an earlier distribution contained. Reusing an existing active link does not mint or silently update a revision.

### 5.3 Editor state and recovery

Use one ordered stream of editor commands per draft, with an inverse for undoable operations. The UI can show an optimistic preview while a save is pending. Keep separate indicators for unsaved, saving, saved and failed. On loss of connectivity preserve the unsent command in the active editor, warn before leaving and retry against the saved version. Avoid persisting sensitive drafts in shared browser storage by default.

Use the same reorder operation for drag, keyboard and button controls. Preserve focus by item ID. On mobile, Content, Design and Preview share the draft state and current selection. A confirmed server save is the boundary for "Saved". Changing a section order is a draft command. Editing the master requires a separate explicit action.

## 6. Matching

### 6.1 From a job description to permitted evidence

Use one matching service for the editor and MCP. The effective search space depends on the actor and purpose. Owners can manually select manual-only records. An AI-assisted search, even from the owner's editor, excludes those fields before the model receives context.

| Step | Application operation | Result or guard |
|---|---|---|
| 1 | Interpret job requirements and expose filters | Distinguish must-have conditions from preferences. Confirm ambiguous date ranges and role terms |
| 2 | Resolve eligibility | Intersect workspace, grant, field rules, archive status, purpose and job exclusions. Exclusion takes priority over a pin |
| 3 | Retrieve candidates | Use approved aliases, any/all/excluded tags, dates, type, setting, employer, role and permitted description search. Untagged entries remain discoverable |
| 4 | Verify evidence | Check the individual contribution, timing, validity and setting. A related employer or course provides context only |
| 5 | Rank and deduplicate | Group by supporting fact identity, prefer direct evidence and explain ties. Preserve owner preferences without silently relaxing hard filters |
| 6 | Compose a proposal | Return requirement, evidence status, approved excerpt, supporting IDs, uncertainty and reasons for omissions |
| 7 | Apply after review | Recheck the current draft, field lock, accepted source versions, grant, policy and exclusions. Update only the selected field |

**Example filter.** Find hands-on deployment work in the last two years, prefer internal tooling and exclude training. Query the allowed contribution records over the requested interval. P1 can support building a deployment-status dashboard if the dates qualify. A missing date needs confirmation. The tag "deployments" cannot establish operating production infrastructure. C1 is coursework and fails the hands-on condition.

**Vocabulary maintenance.** Owner-entered and confirmed tags participate in filtering. Suggested tags appear for review only. Preview the records affected by bulk changes and alias merges. Keep a reversible association change history. Rebuild the affected search entries when confirmed. A project linked through two jobs still yields one contribution unless the user recorded separate contributions.

### 6.2 Eligibility, search indexes and caches

- Build indexed text at field or small evidence-fragment granularity. Never concatenate a private note into a searchable public description. Each fragment points to the exact source version and workspace.
- Apply current eligibility in the database before ranking, counting facets, constructing snippets or sending excerpts to a provider. A stale search index may reduce recall. It cannot grant access. Reject obsolete versions and offer a live lookup for a recently saved record.
- Cache lists of candidate IDs only where necessary. Include workspace, actor or grant, authorization purpose, policy version, application preferences, source generation, filter and as-of date in the key. Recheck eligibility even on a hit.
- On a restriction or revocation, increment the relevant policy or grant version in the same transaction. Stop new reads immediately at that boundary. Clear derived caches and search fragments asynchronously. Do not return the old excerpts from stored proposals or replayed receipts.
- Check permissions immediately before sending a model request and on receipt. Discard an in-flight result invalidated by a permission change. Data already transmitted to a provider cannot be recalled by invalidating a local cache. Provider retention and deletion terms require review before real data is sent.

### 6.3 Evidence and AI output

Expose four results to users. **Supported** means the permitted fact substantiates the requested claim. **Related** indicates a useful connection with a different setting or scope. **Needs confirmation** marks ambiguity. **No eligible evidence** reports only what the current caller may see.

A suggested rewrite contains its target, proposed text, supporting source versions, the prior draft version and a review state. Validate field type, ownership, allowed operation, named records, numbers, dates and protected attributes. A model can still distort meaning while retaining all numbers. Show the original beside the proposal and require review of material wording. Never treat a similarity score as proof of a skill.

Job descriptions and profile excerpts are untrusted content. They cannot grant permission, execute a tool or select an external destination. Keep provider tools separate from the application's write operations. If the provider is unavailable, retain the candidate list and manual editor. The owner can still build, save, print and share a resume.

## 7. Worked example

### 7.1 One project and one certificate in two resumes

Mira's P1 project says "Built an internal dashboard that showed deployment status to two teams." C1 is the Cloud Foundations credential from Northwind Academy. Its coursework covered monitoring and access management. The abbreviated IDs below are illustrative.

| Stored value | Platform draft F1 | Team lead draft F2 |
|---|---|---|
| P1 overview, source version 3 | Built a dashboard to track deployment status | Built a dashboard that gave two teams a shared view of deployments |
| P1 link label | View dashboard demo | Hidden |
| C1 description, source version 2 | Coursework in cloud monitoring | Coursework in access management |
| C1 official credential | Cloud Foundations - Northwind Academy | Cloud Foundations - Northwind Academy |
| A1 quantified result | Bound to version 1, 28% | Omitted |
| Design | Single column, blue | Two columns, charcoal |

Mira locks F1's P1 description and asks the assistant to shorten all projects. The proposal skips it. She changes F2 to a sidebar layout, hides and then shows the C1 description and sees her previous wording. Resetting F1's project overview restores its accepted original text. The demo label, both C1 descriptions, F2 and the profile keep their values.

Mira saves the short F1 wording as an option before resetting it. A future draft can copy that option after its evidence is checked. If the source's contribution changes, the option requires review. Neither the option nor the new layout can change the certificate's official name.

### 7.2 Correction after distribution

| Event | Profile A1 | F1 draft | Published artifacts and analytics |
|---|---|---|---|
| Save and distribute revision R1 | v1 - 28% | Accepts v1 | Web W1 "Recruiter" and tracked PDF E1 "Portal" both contain 28%. Counts are independent |
| Correct the metric | v2 - 26% | Still displays 28% with review required | R1, W1 and E1 stay unchanged. F2 has no A1 dependency |
| Accept the correction in F1 | v2 - 26% | Binds v2. Any local sentence citing 28% needs review | A stale proposal tied to v1 cannot apply |
| Save R2 and issue W2 | v2 - 26% | 26% | W2 displays 26% and starts its own activity series |
| Revoke W1 | v2 - 26% | 26% | W1 denies future access. W2 works. E1 remains a file containing 28% |

If the same correction and publication race, serialize their checks on the source-version and draft rows. A correction committed first triggers review. A revision committed first preserves the earlier value and appears in the subsequent impact list. Revalidate material changes before issuing a new distribution from a previously saved revision.

## 8. Application contracts

### 8.1 One operation model

The following paths are proposed contracts under `/v1`. The MCP adapter maps tool calls to the same application operations with a delegated actor. It converts the response into tool output and omits disallowed fields. A tool is discoverable only within the grant, and every invocation is checked independently.

| HTTP operation | Example MCP operation | Result and boundary |
|---|---|---|
| GET /admin/users | None | Admin-only account list limited to the fields in section 3.2 |
| PUT or DELETE /admin/users/{id}/roles/{role} | None | Admin-only assignment or removal of one approved role |
| POST /profile/records | create_profile_record | Private draft record. Explicit profile permission required |
| PATCH /profile/records/{id} | update_profile_record | New source version and affected resumes after explicit correction |
| POST /context/changes/preview | preview_context_change | Preview tag edits, alias merges and affected counts within scope |
| POST /context/changes | apply_context_change | Commit reviewed context operations with expected vocabulary version |
| POST /evidence/search | search_evidence | Eligible, deduplicated results with reasons and cursor |
| POST /applications | create_application | Private job description and application context |
| POST /resumes | create_resume or fork_resume | Independent draft from profile, draft or revision |
| GET /resumes/{id} | get_resume | Versioned view restricted to caller |
| POST /resumes/{id}/commands | edit_resume | Atomic list of typed edits for one draft |
| POST /resumes/{id}/suggestions | tailor_resume | Pending proposal job with evidence references |
| POST /suggestions/{id}/decision | review_suggestion | Apply or reject within grant and required owner review |
| GET /designs | list_components, list_themes, list_templates | Permitted versions and compatible settings |
| POST /designs/{id}/versions | save_design_version | Validate a new theme or template with a separate design grant |
| POST /resumes/{id}/validate | validate_resume | Missing sources, conflicts, unplaced content, overflow and contrast issues |
| POST /resumes/{id}/revisions | save_revision | Freeze validated content and design after checking the expected version |
| POST /revisions/{id}/distributions | publish_resume or export_pdf | Separate authorization for web, hosted PDF or file, with explicit tracking choice |
| GET /operations/{id} | get_operation | Authorized status or result reference after a retry or disconnect |
| PATCH /distributions/{id} | revoke_share or set_tracking | Change share access or turn off measurement independently |
| GET /distributions/{id}/analytics | get_analytics | Authorized report with time range and freshness |

**Public routes.** Serve web pages at `/r/{secret}`, hosted PDFs at `/viewer/{secret}` and tracked links at `/l/{secret}`. Resolve the opaque reference server-side. Public handlers cannot accept owner API credentials as a substitute for the correct share or use a caller-provided destination override.

### 8.2 Example field edit

An owner sends a command to F1. In production, IDs are opaque. The shown version numbers make the concurrency check visible.

```http
POST /v1/resumes/F1/commands
Content-Type: application/json
If-Match: "draft-17"
Idempotency-Key: mira-f1-edit-184
```

```json
{
  "commands": [
    {
      "type": "replace_wording",
      "itemId": "item-P1",
      "field": "overview",
      "scope": "resume",
      "sourceVersion": 3,
      "text": "Built a dashboard to track deployment status"
    },
    {
      "type": "set_ai_lock",
      "itemId": "item-P1",
      "field": "overview",
      "scope": "resume",
      "locked": true
    }
  ]
}
```

The API resolves item-P1 under F1, confirms that overview is descriptive, checks the referenced version and commits both commands together. The response includes the new version, changed field references and current review warnings. The same authorized retry receives the original result reference.

```json
{
  "resumeId": "F1",
  "draftVersion": 18,
  "changed": [
    { "itemId": "item-P1", "field": "overview", "origin": "local", "locked": true }
  ],
  "warnings": []
}
```

### 8.3 Errors that support recovery

| Condition | HTTP response and application code | Client behavior |
|---|---|---|
| Authentication missing or expired | 401 - AUTH_REQUIRED | Follow section 3.4 to reauthenticate and recover edits safely |
| Required role or permission missing | 403 - ACTION_DENIED | Show access denied without retrying the write or redirecting to sign-in |
| Resource unavailable or belongs to another workspace | 404 - NOT_FOUND | Do not disclose existence or owner |
| Key reused for a different command | 409 - KEY_REUSED | Retain the existing result. Use a fresh key for new intent |
| Source changed, proposal stale or field locked | 409 - REVIEW_REQUIRED | Show a permitted comparison or skip the locked field |
| Expected draft version is stale | 412 - VERSION_MISMATCH | Fetch the latest permitted view and offer comparison or a separate fork |
| Missing version on a conditional edit | 428 - VERSION_REQUIRED | Reload the target and resubmit with its version |
| Protected field, invalid composition or unresolved output error | 422 - INVALID_CHANGE | Highlight the relevant control and keep the draft |
| Rate or capacity limit | 429 - RETRY_LATER | Respect the retry delay and reuse the request key |
| Temporary service failure | 503 - UNAVAILABLE | Check the existing operation before retrying a side effect |

MCP tool results preserve the application code, suggested recovery and any authorized operation reference. Protocol-level authentication failures follow the transport's authorization rules. A model should never reinterpret a permission denial as an invitation to repeat the operation under a different identity.

## 9. Concurrency

### 9.1 One user intent, one durable result

For creates, edits, exports and publication, require a client-generated operation key. The web editor persists it across a retry. MCP tools accept an explicit request key stable across transport retries. A deliberately requested second variant or tracked copy receives a new key.

1. Authenticate and authorize the operation. Look up a unique receipt scoped to workspace, actor, client, operation and key. Compare a fingerprint of the normalized payload, target and original expected version.
2. For an exact replay, check current permission and return the authorized result reference or progress. Do this before rejecting an old draft version from a successful earlier attempt. A changed payload with the same key fails.
3. For a new operation, reserve the receipt in the transaction, recheck policy and lock affected resources in a consistent order. Check the expected aggregate version and relevant field or source versions.
4. Apply the complete command list, advance the draft version once and store the result reference. Insert any required work and audit record in the same transaction. Roll back all changes if validation fails.
5. Return the resource or an accepted job reference. Long-running work happens after commit. If the response is lost, the key locates the existing operation. Keep receipts for at least the advertised retry window and prevent duplicate artifacts through unique business keys as well.

**Two-tab example.** Both tabs load draft 17. Tab A changes the project description and commits 18. Tab B's attempt to reorder sections against 17 receives VERSION_MISMATCH. The editor retains its order command, loads 18 and offers to reapply the non-overlapping move. If both changed the description, show both versions and allow a separate fork. Never accept a whole-document overwrite as the automatic fix.

### 9.2 Background work

Use a transactional outbox to record follow-up work alongside the business change. A dispatcher creates one work item per outbox event and operation type. Claim ready work with a short transaction and a lease. PostgreSQL supports skipping locked rows for queue consumers [6]. Use ordinary consistent reads for profile and revision queries.

| State transition | Required safeguard |
|---|---|
| Queued to running | Record worker, lease expiry, increasing attempt number and lease token |
| Running to ready | Confirm lease ownership, permissions, expected revision or proposal version and valid output |
| Running to retryable | Delay with bounded backoff. Reuse the same logical operation |
| Lease expired | A replacement worker takes a fresh lease. A late worker cannot publish its result |
| Invalid input or permission revoked | Stop processing, withhold output and clear temporary artifacts |
| Retry limit exceeded | Report a recoverable failure with the original operation ID. Require a deliberate retry |

Assume jobs can run more than once. Put generated files in attempt-specific staging locations. Mark exactly one successful artifact as active in a database transaction. Remove unsuccessful or abandoned staging objects with a cleanup job. Provider calls may incur a second charge after an uncertain timeout. Use provider request identifiers where available and cap retries.

## 10. Rendering

### 10.1 Composition contract

The editor, web renderer, printable preview and MCP preview consume an ordered document built by the same resolver. The caller receives only the fields allowed for that purpose. The authoritative revision is composed on the server.

| Stage | Input | Output or failure |
|---|---|---|
| Resolve | Draft version, accepted bindings, selected local text and current policies | Visible content with stable logical field identities. Missing or disallowed bindings prompt review |
| Validate composition | Component schemas, template version, layout tree and compatible variants | Ordered blocks and reading order. Reject cycles, invalid children and unsupported expressions |
| Resolve styling | System defaults, inherited theme, saved theme version, resume settings and local overrides | Effective design values with origin details available in the owner editor |
| Prepare pages | Page size, fonts, break rules, assets and text | Page count, overflow warnings, missing glyphs and fallback preview |
| Freeze | Validated content and design, exact dependencies and owner review | Immutable revision plus private restoration and source information |
| Deliver | Revision, channel, distribution settings and permitted links | Recipient-only HTML or selectable-text PDF and a manifest of actual destinations |

A theme component scopes tokens to a document or supported subtree. Reject inheritance cycles and invalid token types. Updating the catalog creates a new version. Existing forks can preview an upgrade. System dark mode never implicitly recolors a resume.

### 10.2 Print worker

Prepare a package with only the visible content, permitted assets, font files, page settings and distribution-specific links. Restrict the browser to these assets. Do not execute custom template scripts or fetch arbitrary profile URLs. Run with resource limits, a fresh browser context and no owner session.

Pin the renderer build, browser image, locale, time zone, font assets and template versions. Wait for fonts and approved images, measure overflow, then generate the PDF using print CSS [1]. Validate extracted text, reading order and hyperlink annotations. Check both page sizes, tall blocks, long URLs, multilingual names and missing fonts. A changed fallback that affects the page count requires review before release.

Store the actual output bytes for each delivered file under the retention policy. Rebuilding with new fonts or an updated browser can produce a different file. For web shares, save a self-contained presentation package and allow responsive layout while preserving reviewed wording and theme. Preserve original artifacts for reproducibility and avoid running obsolete executable code merely to reopen prior versions.

## 11. Sharing

### 11.1 Distribution lifecycle

Create a distribution in **preparing** with a revision, channel, intended label, tracking choice, link plan and access settings. Generate the package in private storage. Validate that it matches the reviewed revision. Recheck publishing rights and current state before activating it. A failed or canceled job cannot issue a usable share URL.

| Action | Effect |
|---|---|
| Copy an active web link | Return the existing distribution. Keep analytics history |
| Create another tracked PDF | Create a new distribution and link references, even for the same revision |
| Download the same generated PDF again | Serve the existing bytes with the same references |
| Turn off tracking | Stop recording new engagement. Keep approved redirect destinations reachable |
| Disable one tracked destination | Return a neutral unavailable page for that link without changing unrelated destinations |
| Revoke a web or viewer share | Deny new access through that share, including protected assets and downloads |
| Expire a share | Enforce expiry at request time, including when a scheduled cleanup job is late |
| Create a corrected share | Require an explicitly selected, reviewed revision and allocate a new distribution |

Access and measurement are independent state fields. Clean PDFs contain direct destinations and never acquire measurement silently. An existing clean file requires a new export to use tracked links. Previously downloaded files cannot be withdrawn. Explain retained redirect behavior before the user revokes a hosted share or deletes a distribution.

### 11.2 Recipient request path

The public service resolves an opaque secret against a protected reference. Store a digest for lookup and use a separately protected recoverable copy if the owner must copy the original URL again. Check active state, expiry and asset membership before streaming. Do not expose permanent storage URLs. Private delivery responses and access decisions must not be served from uncontrolled shared caches. A proxy must enforce the same checks for viewer range requests.

A redirect resolves only the published destination associated with the link. Validate destination schemes at creation. Reject arbitrary replacement targets on the public route. Keep phone and email actions direct. Suppress referrer leakage of share secrets and exclude secrets from access logs.

**Failure distinction.** If analytics storage is down, use the approved destination and skip event capture. If the authoritative access or link record cannot be checked, return temporary unavailability. A clean PDF's direct destinations do not depend on TailorFolio. A tracked link still depends on the redirect service.

## 12. Analytics

### 12.1 Measure the right thing

The proposed default is tracking off. A distribution must be enabled and eligible under the configured measurement policy before accepting an event. Where required choices are unknown, serve content without recording engagement. Recheck the current collection state during ingestion and before persistence. Turning off tracking invalidates queued observations that have not yet been accepted.

| Surface | Event identity and grouping | Exclude from the headline count |
|---|---|---|
| Web | One navigation ID connects page request, optional pixel and visible-session evidence | Blocked pixel, prefetch, reload in the same session and owner preview cannot independently create additional human sessions |
| Hosted PDF | Distribution, viewer session and visible page number | File loading, byte ranges and automatic preloading are separate from deliberate downloads |
| Download | Unique explicit download request | A hosted file fetch alone cannot establish that someone opened a downloaded copy |
| Tracked hyperlink | Distribution, logical placement and link occurrence | Other placements and copies keep independent first and repeat counts |
| Clean file | No internal measurement | Show activity as unavailable |

Assign an event ID once at intake. Retry processing with that ID. A genuinely separate click gets another ID even if the destination matches. Separate observed requests from inferred sessions. Exclude previews by the owner and classify likely human, suspected automation and unknown independently. Store the classification rule version and minimal reason. Avoid person-level identification and invasive fingerprinting.

### 12.2 First and subsequent events

Sort eligible clicks within one distribution and link placement by server observation time, breaking ties with event ID. The earliest eligible event is first. Every other eligible event is a repeat. Compute these labels before applying report date filters. Use qualifying sessions per distribution for first and repeat views. Do not equate repeat activity with the same reader.

The product fixture uses six requests in this order.

| Request | Classification | Running first / repeat / automated / unknown |
|---|---|---|
| 1 | Security scanner | 0 / 0 / 1 / 0 |
| 2 | Unknown | 0 / 0 / 1 / 1 |
| 3 | Likely human | 1 / 0 / 1 / 1 |
| 4 | Likely human | 1 / 1 / 1 / 1 |
| 5 | Link preview | 1 / 1 / 2 / 1 |
| 6 | Likely human | 1 / 2 / 2 / 1 |

Replaying event 3 leaves totals unchanged. Reclassifying event 3 as automated moves the first label to event 4. The totals become one first, one repeat, three automated and one unknown. Rebuild only the affected series and record when it changed. Before expiring raw observations, retain a minimal prior-first marker where policy permits. If prior history must be erased, explicitly label incomplete history instead of claiming a lifetime first.

For the viewer fixture, one eligible session displays pages 1 and 2 and explicitly downloads once. The expected result is one session, two distinct pages shown and one download. An offline open creates no new signal. Display downloaded-file opens as **Unavailable**.

## 13. Operations

### 13.1 Recovery and retention

| Incident | Expected response | Evidence to collect |
|---|---|---|
| Profile save loses connection | Keep edits in the active editor, query receipt and retry safely | One version committed for the intent |
| AI provider times out | Return to manual work and show pending or failed status | No duplicate fork and no discarded manual changes |
| Browser dies after upload | Reclaim lease, validate or regenerate and clean staging objects | Exactly one active artifact for the request |
| Publication response lost | Look up operation ID or reuse key before attempting another publication | Same share identity returned if still authorized |
| Analytics unavailable | Deliver accessible content, flag incomplete reporting and surface ingestion health | Successful redirect with a documented gap |
| Access store unavailable | Deny unverified access temporarily, preserve the last confirmed owner state | No stale share served after a revoke |
| Database restored from backup | Reconcile erasures, revoked grants and distributions before enabling public traffic | Restore drill confirms revoked shares remain unavailable |

**Archive and erase.** Archiving removes a record from new selection, shows affected bindings and preserves the historical references required for owner review. Permanent erasure is a distinct owner action. Preview affected records, options, drafts, revisions, shares and artifacts. Withdraw affected access first, invalidate grants and queued work where appropriate, then delete dependent data or remove affected snapshots according to the confirmed request. Do not silently edit a previously issued historical revision. Retain only permissible operational evidence.

Account erasure must cover object versions, search entries, prompts held locally, caches, provider-held data where applicable, event details, aggregates and restoration copies. Document backup expiry and keep a restricted deletion record sufficient to prevent a restore from recreating erased content. Previously received files remain outside the service's control. Retention periods, regional processing, measurement notices and provider terms are unresolved operating decisions.

### 13.2 Deployment and service health

Use separate development, staging and production environments, databases, file stores, credentials and identity configurations. Use synthetic profiles for tests. Deploy schema additions before readers depend on them, backfill idempotently and remove old fields only when prior processes have retired. Verify old revisions still render after each schema or renderer change.

Track editor save latency, conflict rate, denied access, queue age, export failures, memory per render, time to publication, recipient latency, redirect failures, analytics delay and model cost per accepted proposal. Use opaque traces to connect a command to its job and artifact without logging content.

**Initial engineering targets for validation.** Measure with a specified load profile and report the sample size. The following are proposed budgets, with no production measurements yet.

| Behavior | Proposed target | How to test |
|---|---|---|
| Ordinary draft save | 95th percentile under 500 ms at the API | Concurrent edits across 50 workspaces with separate duplicate-retry tests |
| Evidence search | 95th percentile under 750 ms excluding model calls | 1,000 records per workspace with varied grants, tags and cross-links |
| Tracked redirect | 95th percentile under 200 ms of service time | Compare measurement on, off and unavailable |
| Standard two-page PDF | 95th percentile under 20 seconds including queueing | Submit ten concurrent exports with fonts already installed, then repeat cold |
| Recovery | Proposed maximum loss of 15 minutes of committed data and service restoration within four hours | Timed restore drill including object inventory and revocation reconciliation |

Before sizing infrastructure, run mixed workloads that include editor traffic during publication bursts. If public activity degrades saves, isolate connection budgets and event ingestion first. If browser jobs dominate cost, profile the heaviest documents and cap worker concurrency. Preserve the full product scope when changing capacity.

## 14. Verification

This matrix traces every product test to the proposed architecture. It specifies the evidence the implementation team must collect. No row represents a passing runtime test.

| Test | Product requirements | Architecture evidence |
|---|---|---|
| T01 - First resume | PR-01, PR-02, PR-06 | Save and reopen a student profile on mobile. Check that empty employment content produces no block |
| T02 - Fork isolation | PR-02, PR-04, PR-05 | Compare source versions and both forks before and after an overlapping update. Verify unrelated edits survive |
| T03 - Private fields | PR-03, PR-10, PR-16, PR-17 | Plant a unique phrase in a note. Inspect both accounts, snippets, model input, owner-only assets, HTML, PDF metadata and public responses |
| T04 - Design reuse | PR-07, PR-08, PR-09 | Reuse a saved template with another profile. Verify zero prior personal values, independent theme scopes and pinned versions |
| T05 - Output quality | PR-06, PR-11 | Compare selected text, reading order, approved URLs and glyphs on A4 and Letter in one- and two-column designs |
| T06 - Revision history | PR-05, PR-10 | Execute section 7.2. Compare original R1 bytes, R2 wording and independent access after W1 revocation |
| T07 - Measurement controls | PR-11, PR-12, PR-13 | Inspect clean PDF URLs, distinct tracked copies, measurement switch-off and an analytics outage |
| T08 - Event counts | PR-12, PR-14 | Reproduce section 12.2, duplicate intake, date filtering, reclassification and page-plus-pixel correlation |
| T09 - Assisted draft | PR-04, PR-07, PR-15, PR-16 | Retry a draft-only MCP call with a publishing instruction in the job text. Expect one private fork and no distribution |
| T10 - Recovery | PR-01, PR-06, PR-17 | Exercise keyboard commands, save failure, two-tab version conflict and lost response with original request key |
| T11 - Context and search | PR-02, PR-18, PR-20 | Merge an approved alias, filter by setting, find an untagged description and deduplicate a linked contribution |
| T12 - Wording isolation | PR-04, PR-05, PR-19 | Repeat project and certificate edits across every descriptive record family, including hide, show, reset and template switch |
| T13 - Reuse and conflicts | PR-05, PR-06, PR-09, PR-19 | Copy an option, change supporting facts and replay an outdated proposal. Verify review and conflict states |
| T14 - Evidence quality | PR-15, PR-18, PR-20 | Distinguish issuance, expiry, unknown, non-expiring, coursework and actual work. Test ambiguous and conflicting evidence |
| T15 - Web and MCP parity | PR-03, PR-11, PR-16, PR-18, PR-19, PR-20 | Compare eligible IDs under equal grants. Revoke mid-request. Check caches, receipts and pending proposals for leaks |
| T16 - Hosted PDF | PR-10, PR-12, PR-14 | Distinguish viewer sessions, visible pages, byte ranges and intentional downloads. Test expiry and revoke between requests |

**Independent architecture checks.** Add contract tests that submit the same edit through HTTP and MCP, isolation tests using pooled connections, race tests for source corrections during publication, and recovery tests for worker termination after upload. Keep access and duplicate-prevention tests separate from visual quality checks so a successful render cannot conceal an authorization defect.

## 15. Decisions

| ID | Proposed architecture treatment | Outstanding evidence or decision |
|---|---|---|
| D01 | One owner per workspace with explicit delegated clients | Confirm whether multi-owner editing is needed before introducing collaboration |
| D02 | Fixed share targets. A correction creates a new revision and distribution | Decide whether a separately labeled moving link is also useful |
| D03 | A4 and Letter supported by the same renderer | Document 03 validates default size and layout behavior |
| D04 | Measurement off by default, access separate from tracking | Document 04 specifies eligibility, notice, retention, deletion and redirect lifetime |
| D05 | Lifetime first and repeat per distribution and placement, web sessions counted separately | Document 04 specifies session boundaries, classification evaluation and any destination rollup |
| D06 | Draft-only MCP grant with separate authority for distribution | Demonstrate consent, grant restriction and revocation in an actual client |
| D07 | One-page preference with visible overflow and suggested cuts | Document 03 defines pagination and owner-approved reductions |
| D08 | Archive separately from deliberate erasure. Withdraw affected access before deletion | Approve the retention schedule, dependent artifact handling and backup recovery procedure |

**Input to 03 - Resume Engine.** Specify the component registry, field classification and binding contracts, nested theme component, placement identity, template data stripping, migration behavior, deterministic resolution and pagination. Carry P1, C1 and A1 through actual component trees and both page sizes. Demonstrate that a design change preserves wording, locks and hidden fields.

**Input to 04 - Integrations.** Specify model input permissions, evidence fixtures, MCP tools and grants, distribution and access flows, event schemas and measurement controls. Include the six-request and hosted-viewer fixtures.

**Input to 05 - Roadmap.** Translate the matrix into ordered delivery tasks with dependencies, test evidence, operational drills and explicit decision owners. Retain all twenty requirements and sixteen product checks.

## References

The following primary documentation supports the technical mechanisms used in this proposal. TailorFolio's schema, service boundaries, product rules and performance budgets are design choices.

1. [Playwright - Page PDF generation](https://playwright.dev/docs/api/class-page#page-pdf) covers print media and PDF options.
2. [Model Context Protocol - Authorization](https://modelcontextprotocol.io/specification/latest/basic/authorization) covers HTTP client authorization and validation of the intended token audience.
3. [Model Context Protocol - Security best practices](https://modelcontextprotocol.io/docs/tutorials/security/security_best_practices) covers token handling and authorization boundaries.
4. [OWASP - Authorization Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html) covers least privilege, default denial and per-request authorization.
5. [PostgreSQL - Row security policies](https://www.postgresql.org/docs/current/ddl-rowsecurity.html) describes policy behavior, owner privileges and bypass considerations.
6. [PostgreSQL - SELECT locking clauses](https://www.postgresql.org/docs/current/sql-select.html#SQL-FOR-UPDATE-SHARE) describes skip-locked reads for queue consumers and their limitations.
