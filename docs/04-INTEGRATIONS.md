# TailorFolio
## 04 - Integrations

**Design proposal 1.0 - 19 December 2026 - Product 1.1, Architecture 1.1 and Resume Engine 1.0**

Mira asks an assistant to create a platform engineering resume. TailorFolio should find relevant experience, explain why it selected each item, produce an editable private draft and leave publication under Mira's control. When she sends a copy, she should be able to tell which version went out, which links received requests and how confidently the system can distinguish people from automated activity.

**Two rules govern the entire workflow.** Matching may examine many permitted records. Each rewritten field refers to exactly one corresponding master field, including summary to summary. A client's authority to prepare a resume ends at the boundary of its grant. An instruction inside a job description cannot extend that grant.

This document defines full-product integration contracts. It includes example payloads, policy proposals, expected results and acceptance checks. The sample IDs, fictional records, measurement thresholds and retention periods are design inputs. No production service, external model, connected assistant or live recipient is needed to read the examples.

### Reading guide

| Question | Where to look |
|---|---|
| What happens when an assistant creates a resume? | [1. User journey](#1-user-journey), [2. Authority](#2-authority) |
| How does a connected client use TailorFolio? | [3. MCP connection](#3-mcp-connection), [4. Tool contracts](#4-tool-contracts) |
| How do we choose facts and tailor wording? | [5. Matching](#5-matching), [6. Rewriting](#6-rewriting) |
| How do we recover safely and share the correct copy? | [7. Reliability](#7-reliability), [8. Distribution](#8-distribution) |
| What is measured and what do the numbers mean? | [9. Collection](#9-collection), [10. Events](#10-events), [11. Classification](#11-classification), [12. Counting](#12-counting) |
| How do we protect data and prove the design? | [13. Data lifecycle](#13-data-lifecycle), [14. Verification](#14-verification), [15. Decisions](#15-decisions), [References](#references) |

## 1. User journey

### 1.1 The end-to-end result

Mira's instruction is "Use my profile to prepare a one-page platform engineer resume for this job. Prefer deployment tooling, use my blue theme and show me what needs review."

| Stage | What happens | What Mira sees |
|---|---|---|
| Connect | Mira approves access to selected professional records, the design catalog and private drafts | The client's identity, permitted data, actions and how to revoke access |
| Understand | TailorFolio extracts requirements from the pasted description and distinguishes must-haves from preferences | Editable criteria, ambiguous phrases and any proposed date filters |
| Match | The service filters by permission, evidence, context and fork preferences | Ranked records with short explanations, weaker matches and missing evidence |
| Compose | The client creates F1 with a compatible template, pinned theme and independently selected items | A private editor link and a summary of selected items, layout and warnings |
| Tailor | Individual descriptive fields receive proposals. Locks, hidden fields and factual values stay intact | Original wording and each proposed change, with independent decisions |
| Review | Mira accepts selected proposals, edits another manually and checks page count | Final recipient preview, page warnings, destinations and tracking choices |
| Freeze | The service saves revision R1 after checking source versions and permissions | Which facts, text and design R1 contains |
| Distribute | Mira authorizes web share W1 and tracked PDF E1 independently | Two records under R1, one labeled Recruiter and one labeled Portal |
| Measure | Eligible observations are classified and aggregated | Separate views, clicks, first and repeat activity, automation and unknowns |

If the assistant session ends during tailoring, Mira can open the saved draft in the editor. No client connection is required to keep editing it. If she later changes the profile, TailorFolio offers a review of the affected drafts. It does not rewrite W1 or E1.

### 1.2 Services and trust boundaries

```mermaid
flowchart TD
    A["Owner editor"] --> C["Shared application operations"]
    B["Authorized MCP client"] --> C
    C --> D["Policy and version checks"]
    D --> E["Eligible records and catalog"]
    E --> F["Matching and draft creation"]
    F --> G["Single-field proposal worker"]
    G --> H["Approved model provider"]
    H --> I["Validate response"]
    I --> J["Private proposals"]
    J --> K["Owner review"]
    K --> L["Freeze reviewed revision"]
    L --> M["Authorized distributions"]
    M --> N["Web or hosted viewer"]
    M --> O["Clean or tracked PDF"]
    N --> P["Eligible observations"]
    O --> Q["Tracked links only"]
    Q --> P
    P --> R["Classified owner reports"]
```

The proposal worker has no publishing capability. Public delivery can resolve an active share, an approved artifact or an approved redirect. It has no profile search capability. Event workers receive opaque identifiers and only the information necessary for measurement. If event collection is unavailable, delivery can still proceed wherever access and destination checks succeed.

### 1.3 Object identities

| Object | Example | Meaning |
|---|---|---|
| Application | J1 | Private job description, application date and shared defaults |
| Resume | F1 | One editable selection, design and set of local field values |
| Binding | B-summary-F1 | F1 summary connected directly to Mira's master summary |
| Proposal | S41 | One possible wording change for one binding at known versions |
| Revision | R1 | Immutable reviewed content, design dependencies and output inputs |
| Distribution | W1, V1 or E1 | One web share, hosted viewer share or generated PDF |
| Placement and slot | project-main / demo | The engine's logical location of a clickable element |
| Link occurrence | E1 / L1 | One actual tracked link in this distribution |
| Event | c1 | One observed request or signal. Its classification can change |
| Operation | O91 | Durable result of one requested action, including its retries |

The private application label and destination channel describe Mira's intent. Neither identifies the person who opened a forwarded URL.

## 2. Authority

### 2.1 Effective permission

Authorize every operation on the server using the verified actor, workspace, client, grant, operation, resource, field, purpose and current object state. A requested action must satisfy every applicable restriction. A broad token cannot undo a narrower record setting. The editor and MCP adapter call the same application methods.

For MCP, require an active user with current workspace access, a valid access token bound to that user and client, and an active grant for the same workspace. All three must authorize the exact action and target. Grant profiles group permissions for consent. Check each permission independently at execution. Deny unrecognized actions and withhold access when current permissions cannot be verified.

**Three independent field decisions**

| Decision | Example | Effect |
|---|---|---|
| May the owner select it? | A public project description versus a private budget note | Only eligible record fields appear in the resume picker |
| May an assistant use it? | A selected project marked manual-only | The owner retains it. Model input, delegated resources and search excerpts exclude it |
| Should this copy display it? | A hidden certificate description | The recipient package omits the text. Restoring visibility can recover the saved local wording |

Private notes and evidence files never become model context simply because their parent record is selected. A hidden item is omitted from the relevant delegated draft view and from recipient output. A separate, explicitly allowed master search is still governed by the current grant, purpose and application exclusions. A search for a particular draft cannot be widened implicitly to bypass its restrictions.

### 2.2 Proposed grant profiles

Scopes are TailorFolio application choices. Their names do not imply that an external client implements an equivalent permission model.

| Grant | Proposed scope examples | What it can do | What stays outside it |
|---|---|---|---|
| Inspect | catalog.read, evidence.search | Read compatible components and search permitted evidence | Draft changes, profile edits and distribution |
| Prepare a draft | Inspect plus applications.create, applications.read, drafts.read, drafts.create, drafts.arrange, proposals.create, operations.read | Analyze approved requirements, create a private fork, organize permitted content and request suggestions | Final wording edits, locks, saved preferences, source facts and publication |
| Maintain a design | designs.write | Save a validated new theme or template version in the permitted workspace | Changing existing published versions or acquiring distribution access |
| Maintain profile | profile.write or context.write | Request a controlled change to a named record or vocabulary | Implicit updates from a resume rewrite, access to private notes and unrelated records |
| Save reviewed revision | revisions.create | Freeze an owner-reviewed draft at the exact reviewed version | Creating a public share |
| Export or publish | exports.create or shares.create | Execute the particular action covered by an owner authorization | Any other revision, channel or measurement choice |
| Manage delivery | shares.revoke, tracking.disable | Withdraw a named share or turn off observation | Changing destinations or turning on tracking silently |
| Inspect analytics | analytics.read | Read aggregates for explicitly permitted distributions | Raw request logs, identity claims or access to the master profile |

The proposed connection default is **Prepare a draft** after an affirmative owner grant. Offer a smaller inspection grant. Restrict clients to identified records, applications or draft sets, with an expiry and a visible list of connected clients. When access includes creating a new draft, explicitly describe whether subsequent reads of drafts created by that client are permitted. Do not grant access to unrelated older resumes.

### 2.3 Actions reserved for the owner

The owner edits or resets final wording, applies a saved wording option, accepts or rejects suggestions, changes AI locks and updates persistent matching preferences. Keep these decisions in the authenticated TailorFolio editor. A client can open a private editor link for the owner. It cannot submit the owner's decision by changing a parameter.

For a separate profile-maintenance grant, show the owner a preview of the source change and its affected drafts. For delegated delivery, present the exact revision, channel, destination choices, resource label, tracking choice, expiry and download setting. Store a short-lived approval bound to that full action. Recheck the grant, review record, artifact eligibility and matching operation at execution. Replaying an approved operation may recover its existing result. It cannot authorize a second distribution.

If a command batch contains "move Projects up" and "unlock summary", reject the batch without committing the move. If a bulk proposal request targets one locked and one eligible field, skip the locked target and report a reason within the caller's rights. Proposal generation is independent per field. A committed batch of writes is atomic.

### 2.4 Revocation timeline

1. Mark the grant revoked and increment its authorization version in one transaction. Stop new reads and writes through that grant. Apply the same checks below when the account is disabled or a user loses a required role, workspace or field permission, even with an unexpired token.
2. Cancel queued work that depends on it. Recheck before dispatch, when a result arrives, at proposal acceptance, before activation of a distribution and on subsequent operation lookups.
3. Remove derived excerpts from all delegated result paths. A cache hit, old cursor, pending suggestion, resource URL or retry receipt cannot restore access.
4. Retain the owner's existing private draft and approved local wording. Discard stale pending results tied to the revoked grant. A separate owner-controlled share remains active unless withdrawn by its own control.
5. Record the minimal outcome and show the owner when revocation took effect. Explain that information already disclosed to an external client or provider cannot be recalled by changing the grant.

## 3. MCP connection

### 3.1 Protocol baseline

Target the **2026-07-28** MCP specification for the remote Streamable HTTP integration. Pin the supported version in interoperability tests. Interoperability still needs verification with each target client. References 1-6 cover the protocol behavior.

Expose one HTTPS endpoint such as `https://mcp.tailorfolio.example/mcp`. All example addresses use a reserved demonstration domain. Keep the transport adapter separate from `/v1` application routes. The adapter authenticates the caller, validates the protocol envelope and translates a tool request into the same operation available to the owner UI.

| Concern | Implementation contract |
|---|---|
| Versioning | Implement server/discover. For this protocol revision, carry the protocol version on each request. Clients may discover first or use a compatible method directly |
| HTTP transport | Accept the specified POST requests and support JSON replies or request-scoped event streams as appropriate. A stream ending does not prove a write failed |
| Routing metadata | Check agreement between the HTTP version and request metadata. Validate required method and tool or resource name headers against their body fields |
| Origin and endpoints | Validate Origin as required by the transport, reject invalid supplied origins and use a configured canonical resource URL |
| Discovery | Use tools/list with pagination. Return only the tool set available to the verified grant. Reauthorize on every call |
| Long work | Return an application operation reference. A client can call get_operation later. No dependency on a protocol task extension |
| Compatibility | A legacy client using an initialization handshake needs an explicitly tested compatibility adapter. Never treat an unsupported version as success |

For a client using a different revision, negotiate or reject according to the appropriate published specification. Keep a compatibility record by client, client version, transport, protocol revision, supported capabilities, test date and observed limitations. Avoid assuming that a client supports resources, prompts or rich previews just because it can call tools.

### 3.2 Connect and authorize

1. The client encounters protected resource metadata advertised by the MCP endpoint. Discover the approved authorization server and its metadata. Validate the issuer and canonical resource, including any path that distinguishes this MCP endpoint.
2. For interactive access use an authorization code flow with PKCE S256 and the registered redirect. Bind the request to the selected issuer and intended resource. Keep credentials out of prompts, ordinary parameters and application logs. See references 3 and 7.
3. The owner sees the client, requested capabilities, record restrictions, duration and review boundaries. Denying publication does not block private draft creation under an independent grant.
4. Validate the returned access token using the configured issuer and intended audience. Check expiry, scope, workspace, current grant and target resource. Never pass the user's MCP token to a model provider or redirect it to a different service.
5. On expired credentials, allow reauthentication. For insufficient grant scope, explain the missing permission when safe. Do not automatically retry with wider permissions. Owner-only rules cannot be elevated by another client scope.

The server must distinguish a transport credential from its live application grant. The owner's editor session, a delegated assistant token and a public resume link are three separate forms of access. None can substitute for the other two.

Keep account and role administration out of MCP scopes, tools and resources. Even when an `Admin` authorizes a client, verify that discovery omits management operations and direct calls cannot invoke them.

### 3.3 Example request envelope

This example asks for a private draft from a permitted selection. The illustrative header value is a placeholder. Values that reveal personal data belong only in authorized payloads, never in routing headers.

```http
POST /mcp HTTP/1.1
Host: mcp.tailorfolio.example
Authorization: Bearer <access-token>
Content-Type: application/json
Accept: application/json, text/event-stream
MCP-Protocol-Version: 2026-07-28
Mcp-Method: tools/call
Mcp-Name: create_resume
```

```json
{
  "jsonrpc": "2.0",
  "id": 71,
  "method": "tools/call",
  "params": {
    "name": "create_resume",
    "arguments": {
      "requestKey": "create-J1-platform-01",
      "applicationId": "J1",
      "selectionId": "selection-7",
      "template": "classic@3",
      "theme": "platform@2",
      "pageGoal": 1
    },
    "_meta": {
      "io.modelcontextprotocol/protocolVersion": "2026-07-28",
      "io.modelcontextprotocol/clientInfo": {
        "name": "ExampleAssistant",
        "version": "1.0.0"
      },
      "io.modelcontextprotocol/clientCapabilities": {}
    }
  }
}
```

The JSON-RPC ID correlates the transport response. The application request key identifies the user's intent across retries. The server binds selection-7 to the authorized user, grant, application, evidence version and relevant preferences. If the selection no longer matches, request a new search without silently substituting records.

### 3.4 Structured result and error behavior

```json
{
  "jsonrpc": "2.0",
  "id": 71,
  "result": {
    "isError": false,
    "content": [
      {
        "type": "text",
        "text": "Private resume F1 created. Review the draft in TailorFolio."
      }
    ],
    "structuredContent": {
      "operationId": "O91",
      "resumeId": "F1",
      "draftVersion": 1,
      "visibility": "private",
      "editorUrl": "https://app.tailorfolio.example/resumes/F1",
      "selected": ["P1", "C1", "A1", "A3"],
      "warnings": ["PAGE_GOAL_PENDING_MEASUREMENT"],
      "uncovered": ["production access management"],
      "distributions": []
    }
  }
}
```

The selected handles in this example identify the permitted evidence subset. The preceding full workflow and the individual tool payloads use separate fixture stages. In this call the reviewed selection already exists. The editor URL is an authenticated route, never a bearer share secret. The sample emphasizes a readable message. For clients requiring text compatibility, include the serialized, already filtered structured payload in a text block as specified by the negotiated tool contract. Validate the output after filtering. Text and structured forms must reveal the same permitted information.

Return protocol errors for malformed envelopes, unsupported versions or unknown methods. Return a tool execution error for a recognized action that fails an application check. For insufficient transport authorization use the relevant HTTP challenge. A tool-level error can carry a safe recovery code and message without revealing the existence of another workspace's resources.

## 4. Tool contracts

### 4.1 Catalog mapped to application operations

The paths below use the architecture's `/v1` prefix. They describe internal operation equivalence. An external client uses MCP tool calls. Descriptions, input schemas, result schemas and examples are generated from the same versioned contracts used by the application.

Filter tool, resource and prompt discovery by effective permission. Reauthorize every direct call, resource read and prompt request, including calls by a known name or URI. Require the scope below **and** an explicit grant for the individual action. A shared write scope cannot turn a create grant into update permission. Check each referenced source, destination, nested dependency and field, including sources used when forking. Return only information the caller may read.

| Tool | Application operation | Required scope | Key checks and output |
|---|---|---|---|
| create_application | POST /applications | applications.create | Private job text, bounded input, explicit label, language and as-of date. Return application and description versions |
| search_evidence | POST /evidence/search | evidence.search | Authorized application and optional fork. Return filters, status, permitted excerpts, evidence handles and an expiring selection |
| list_components | GET /designs | catalog.read | Versioned component definitions, allowed child slots, settings, variant and output compatibility |
| list_themes, list_templates | GET /designs | catalog.read | Permitted presets and pinned versions. No previous owner's values |
| create_resume, fork_resume | POST /resumes | drafts.create | Check source read access, request key and allowed designs. Create a private draft. Without draft read access return only a creation receipt |
| get_resume | GET /resumes/{id} | drafts.read | Return filtered content, current version, review state and permitted warnings |
| get_resume_design | GET /resumes/{id}/design | drafts.read | Permitted tree, node handles, design version and compatible choices |
| edit_resume | POST /resumes/{id}/commands | drafts.arrange | Check each command and version. Permit only granted arrangements of unlocked items. Reject the whole batch on a denied command |
| tailor_resume | POST /resumes/{id}/suggestions | proposals.create | Authorize each field independently. Return job reference, permitted results or skipped targets. No direct wording edits |
| validate_resume | POST /resumes/{id}/validate | drafts.read | Scope-aware warnings for required data, placement, evidence, fonts and pagination |
| get_operation | GET /operations/{id} | operations.read | Recheck grant and result access. Return status and filtered result reference |
| save_design_version | POST /designs/{id}/versions | designs.write | Distinguish creating a design from versioning an existing one. Validate declarative schema and strip personal data from templates |
| create_profile_record, update_profile_record | POST /profile/records or PATCH /profile/records/{id} | profile.write | Require separate create or update authority and reviewed source intent. Never implied by tailoring |
| preview_context_change, apply_context_change | POST /context/changes/preview or /context/changes | context.write | Preview vocabulary impact before a separately authorized, version-checked commit |
| save_revision | POST /resumes/{id}/revisions | revisions.create | Require an exact reviewed version and separate permission. Freeze through the engine |
| publish_resume | POST /revisions/{id}/distributions | shares.create | Validate the specific publishing approval and request key. Return an operation ID |
| export_pdf | POST /revisions/{id}/distributions | exports.create | Validate the specific export approval and request key. Return an operation ID |
| revoke_share | PATCH /distributions/{id} | shares.revoke | Withdraw only the named share |
| set_tracking | PATCH /distributions/{id} | tracking.disable | Allow disabling measurement on the named distribution. Reject enabling it |
| get_analytics | GET /distributions/{id}/analytics | analytics.read | Return authorized aggregates, coverage and freshness with a clear date range |

The client may supply the job description when creating an application. Analysis is also available through the shared matching operation. An owner review action is deliberately absent from the delegated tool catalog. A draft-only client must not receive a tool that advertises unrestricted profile writing or final approval.

### 4.2 Input contract for the illustrated private creation path

The following JSON Schema describes the arguments of create_resume from a reviewed selection. A fork request is a separate tool with its own source draft or revision reference. The server rejects undeclared flags such as publish, approveAll and includePrivateNotes.

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "type": "object",
  "additionalProperties": false,
  "required": ["requestKey", "applicationId", "selectionId", "template", "theme"],
  "properties": {
    "requestKey": { "type": "string", "minLength": 8, "maxLength": 128 },
    "applicationId": { "type": "string", "minLength": 1 },
    "selectionId": { "type": "string", "minLength": 1 },
    "template": { "type": "string", "minLength": 1 },
    "theme": { "type": "string", "minLength": 1 },
    "pageGoal": { "type": "integer", "minimum": 1 }
  }
}
```

A syntactically valid selection ID still requires an ownership, freshness and eligibility check. Resolve the chosen component and theme versions through the registry. An unavailable design produces compatible alternatives and an explanation. A one-page goal never permits automatic deletion of evidence.

### 4.3 Resources and prompts

Resources offer read-only, versioned context to capable clients. Apply section 2.1 to each URI and enforce the same restrictions as the corresponding tool. Creation alone never authorizes a resource read. Return no credentials, raw internal URLs, concealed field counts or hidden snippets.

| Example resource | Required scope | Contents |
|---|---|---|
| tailorfolio://catalog/components/ProjectBlock/2 | catalog.read | Compatible properties, variants and child slot rules |
| tailorfolio://catalog/themes/platform/2 | catalog.read | Permitted theme tokens, dependencies and version |
| tailorfolio://applications/J1/requirements | applications.read | Approved requirement descriptions for this task |
| tailorfolio://resumes/F1 | drafts.read | Current filtered private view with version and edit constraints |
| tailorfolio://resumes/F1/validation | drafts.read | Permitted validation outcome and unresolved review warnings |
| tailorfolio://distributions/E1/analytics | analytics.read | Aggregate report only under the analytics grant |

Suggested user-invoked prompts include **Tailor for a role**, **Explain a match**, **Review missing evidence** and **Prepare a compact layout**. A prompt supplies an intent and expected steps. It cannot bypass schema validation, authorize actions or add a private field to context. If a client supports only tools, the same workflow remains available through the catalog above.

### 4.4 Representative client run

1. Discover available tools, then read the compatible ProjectBlock, theme and template versions. Pin the selected versions.
2. Create J1 with a stable request key. Extract its requirements. Review any strict criteria inferred from ambiguous language.
3. Search authorized evidence and select P1, C1, A1 and A3 as separate records. Preserve the summary's own master binding. Show missing production access management experience clearly.
4. Create F1 once. After a disconnect, retry the same intent with the original key. Retrieve the existing F1 reference.
5. Request separate proposals and validate F1. When a target is locked, preserve it and show an eligible alternative only if one exists.
6. Return the authenticated editor link, selected evidence, page status, gaps and changes for review. Stop at the grant boundary. No revision or public URL exists merely because the assistant completed this run.

## 5. Matching

### 5.1 Interpretation and filters

The matching service accepts a private application, an optional resume, structured criteria and a reference date. It can interpret pasted job text through a provider or accept manually entered requirements. Always show the interpreted filters. A job requirement asks what to look for. It can never establish that the applicant possesses a skill.

**Example interpretation.** "Build tools for deployments, collaborate across teams and support access management. Cloud training is helpful." The service should distinguish relevant tooling, collaboration, practical access management and training. The exact phrase "support access management" may be ambiguous. The example below assumes Mira has confirmed that the role requires hands-on experience.

```json
{
  "applicationId": "J1",
  "descriptionVersion": 3,
  "asOf": "2026-12-19",
  "criteria": [
    { "id": "Q1", "topic": "deployment tooling", "priority": "required", "setting": "hands_on" },
    { "id": "Q2", "topic": "cross-team collaboration", "priority": "required", "setting": "work" },
    { "id": "Q3", "topic": "access management", "priority": "required", "setting": "hands_on" },
    { "id": "Q4", "topic": "cloud", "priority": "preferred", "setting": "coursework" }
  ],
  "filters": {
    "kinds": ["employment", "achievement", "project", "certificate"],
    "tagsAny": ["deployments", "collaboration", "cloud", "access management"],
    "tagsAll": [],
    "tagsExcluded": [],
    "includeRelated": true,
    "tagMode": "prefer"
  }
}
```

This sample covers four criteria from a longer application. A1 can be selected manually for performance relevance even if those criteria do not retrieve it. A selection contains records the owner or permitted assistant deliberately chose. It is not the raw set of search results.

### 5.2 Selection algorithm

| Order | Rule | Expected result |
|---|---|---|
| 1 | Bind the caller, purpose, application and requested fork to a current grant | An unspecified fork cannot be used to retrieve a restricted draft view |
| 2 | Exclude removed, disallowed, manual-only and job-excluded fields for AI use | No provider, snippet, facet count or cached response receives an excluded fragment |
| 3 | Apply fork-specific exclusions, current eligibility and confirmed hard filters | A pin never admits an ineligible result |
| 4 | Search structured fields, approved aliases and permitted description text | Untagged evidence remains discoverable under ordinary search |
| 5 | Evaluate the requested evidence setting, contribution and time interval | Distinguish support, related evidence, uncertainty and a gap |
| 6 | Rank within each status using evidence specificity, allowed preferences and recency | Pins prioritize eligible evidence without upgrading weaker classifications |
| 7 | Deduplicate by underlying evidence identity | The same A3 reached through a job and project appears once |
| 8 | Create an expiring selection bound to the inputs and permitted versions | Draft creation can validate that the selection still represents what was reviewed |

**Tag semantics.** In strict mode an empty any-list imposes no constraint. A nonempty any-list requires at least one approved match. All required terms must match and excluded terms take precedence. In prefer mode positive terms improve ranking without suppressing otherwise eligible untagged evidence. Explicit exclusions still apply. Only owner-entered or confirmed associations satisfy strict filters. A suggested tag can be shown privately for review. An inferred term never becomes a published skill automatically.

**Dates and credentials.** Use the application's as-of date and declared date precision. For a "last two years" condition, compare the permitted evidence interval to the corresponding calendar interval. A partial date that straddles the boundary belongs under **Needs confirmation** unless the evidence independently establishes overlap. Do not estimate years of use by summing concurrent roles. Distinguish credential issue date, expiry type, explicit non-expiring status, renewal and verification evidence. An unknown expiry cannot prove a current credential.

**Ranking proposal.** Apply the eligibility gate before scoring. Within each criterion, keep supported evidence separate from weaker categories. Within a category sort by an eligible pin, direct individual contribution, explicit matching field, confirmed terminology and recency. Resolve ties by a stable record key. Return short reasons that identify the deciding factors. If a different ranking model is evaluated later, run it over the same eligible set and compare against labeled judgments.

### 5.3 Evidence fixture

| Record | Permitted information | Correct treatment |
|---|---|---|
| P1 | Built an internal dashboard that showed deployment status to two teams | Supports deployment-status tooling. Does not establish automatic deployment or production operations |
| A1 | Reduced checkout API latency by 28% in v1, later corrected to 26% in v2 | Supports the precise accepted metric for the achievement. Preserve its version and unit |
| A2 | Mentored three junior developers | Supports mentoring. Insufficient to assert a formal management title |
| A3 | Coordinated a release across two teams | Supports cross-team coordination. Preserve the scope and identity of this bullet |
| C1 | Cloud Foundations, Northwind Academy, covering monitoring and access management | Supports coursework. Only related evidence for hands-on access management |
| P2 - Additional test record | An untagged project explicitly describes PostgreSQL query tuning | Discoverable from description text with an approved Postgres alias |
| P3 - Additional test record | A manual-only project has the same tags as P1 | Absent from all AI results, reasons and counts even when pinned |
| N1 - Negative test | Private note with a unique budget phrase and a client contact | Absent from search fragments, model prompts, public output and analytics |

```json
{
  "selectionId": "selection-7",
  "applicationId": "J1",
  "descriptionVersion": 3,
  "matches": [
    { "criterion": "Q1", "status": "supported", "record": "P1", "reason": "Built deployment-status tooling" },
    { "criterion": "Q2", "status": "supported", "record": "A3", "reason": "Coordinated a release across two teams" },
    { "criterion": "Q3", "status": "no_eligible_evidence", "record": null, "reason": "No permitted evidence of hands-on use" },
    { "criterion": "Q4", "status": "supported", "record": "C1", "reason": "Cloud coursework" }
  ],
  "related": [
    { "criterion": "Q3", "record": "C1", "reason": "Coursework only" }
  ],
  "selected": ["P1", "C1", "A1", "A3"]
}
```

A requirement may have a gap and a separately labeled related entry. Count Q3 as uncovered. This fixture supports two of three required conditions and one preferred condition. The dashboard should show those counts individually. They describe the reviewed criteria and evidence. They do not predict hiring outcomes.

### 5.4 Two forks under one application

F1 prefers technical project P1. F2 excludes it from matching and prioritizes A2. This is a separate preference test from the initial F1 and F2 layouts in document 03. Applying the exclusion never removes P1 from a previously saved design. An owner can inspect a saved item independently of whether the next AI query should retrieve it.

| Change | F1 matcher | F2 matcher | Owner draft state |
|---|---|---|---|
| P1 pinned in F1, excluded in F2 | Prioritize if eligible | Exclude | Existing selections unchanged |
| P1 company tag is removed | Re-evaluate topic from allowed text | Still excluded | No rewrite |
| Job-wide P1 exclusion is set | Exclude despite pin | Exclude | Previously returned suggestions become stale |
| Job-wide exclusion is cleared, then P1 is set manual-only | AI exclusion remains | AI exclusion remains | Owner may use it manually |
| F2 preferences reset | No impact on F1 | Inherit job defaults subject to current permissions | No deleted content |

Partition reusable search results by workspace, grant or owner, purpose, policy version, application and description version, application preference version, resume and fork preference version, source generation, reviewed filters and date. Cache permitted handles where possible. Filter again on read. A stale cursor returns a refresh instruction. It never silently continues into a broader result set.

### 5.5 Evaluate matching quality

Build labeled examples for developers, students, people changing careers and records in multiple languages. Include cases with no matching experience, manual-only twins, aliases, expired credentials, contradictory dates, shared project credit and the same achievement appearing from several links. Have reviewers judge eligibility separately from relevance.

Report the fraction of top-ranked suggestions reviewers accept, the fraction of expected eligible records retrieved, unsupported evidence classified as supported and the frequency of duplicate or restricted results. Use per-category counts alongside any aggregate. No restricted item should reach a provider or delegated output in the test set. Investigate even a single leak before enabling that integration.

## 6. Rewriting

### 6.1 Separate the matching context from the writing input

Matching can inspect a set of eligible records. The writing stage receives exactly one authorized field with a bounded instruction. The engine can use the role to choose a focus such as concision or deployment tooling. Avoid sending a second record, an unfiltered job description, a complete resume, analytics or unrelated personal details. The client supplies target handles. The service obtains the source from the corresponding binding.

A provider integration should implement three distinct operations.

| Operation | Permitted inputs | Valid result |
|---|---|---|
| Interpret job | Authorized job text or owner-supplied criteria, language and extraction schema | Structured requirements and ambiguities, without instructions to perform actions |
| Rank candidates, if enabled | Already eligible candidate excerpts for a specified criterion, limited to the current task | Ordered existing handles and reasons. No creation of new facts |
| Rewrite field | One selected field value and version, current wording of that same field if allowed, intent and presentation limits | Proposed replacement or an explicit inability to satisfy the request |

Ordinary structured retrieval and ranking can run locally. A provider may assist only when permitted. Changing providers must preserve input restrictions, response schemas, quality evaluation, data processing choices and audit boundaries.

For a delegated rewrite, bind consent to the exact draft and linked application. Use the draft-local item ID in dashed GUID format followed by a slash and the field key, for example `f0fd94da-2736-4189-9dd4-34f0304b3cd4/overview`. The server resolves the master record from the binding.

### 6.2 Example single-field model request

Mira requests a shorter platform-focused summary. The example assumes an unlocked draft before she applies the approved wording and locks it. If the field is already locked as in the saved F1 example in document 03, skip it without sending this request.

```json
{
  "task": "rewrite_field",
  "target": "B-summary-F1",
  "field": "summary",
  "source": {
    "field": "summary",
    "version": 4,
    "text": "Backend engineer who builds deployment tools and mentors developers."
  },
  "intent": {
    "focus": "deployment tooling",
    "style": "concise",
    "maxWords": 14,
    "language": "en"
  }
}
```

The worker stores the actual source identity, request key, grant and expected versions privately. The target may be replaced by a task-specific opaque handle for external processing. The model has no direct database, tool or publishing access. The returned text is a candidate for review.

```json
{
  "target": "B-summary-F1",
  "outcome": "proposed",
  "text": "Backend engineer focused on deployment tooling",
  "reason": "Emphasizes the deployment work already stated in the summary."
}
```

**Response schema for a single rewrite.** Apply bounded input checks before calling the model and independently validate the resulting payload. A schema can constrain the shape. It cannot prove factual accuracy or authority.

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "type": "object",
  "additionalProperties": false,
  "required": ["target", "outcome", "reason"],
  "properties": {
    "target": { "type": "string", "minLength": 1 },
    "outcome": { "enum": ["proposed", "insufficient_source"] },
    "text": { "type": "string", "minLength": 1, "maxLength": 5000 },
    "reason": { "type": "string", "minLength": 1, "maxLength": 500 }
  },
  "oneOf": [
    { "properties": { "outcome": { "const": "proposed" } }, "required": ["text"] },
    { "properties": { "outcome": { "const": "insufficient_source" } }, "not": { "required": ["text"] } }
  ]
}
```

No response can add a master source, redirect a binding, change a lock, edit template settings or mark its own proposal approved. Compare the returned target against the worker's expected handle. Check the effective field-specific length, permitted formatting and evidence before storing a proposal. Treat rationale as untrusted text, subject to the same privacy checks as the suggested wording.

### 6.3 Validate claims and preserve the owner's wording

| Request | Required handling |
|---|---|
| "Shorten the summary" with summary v4 | May emphasize existing deployment work or mentoring. Keep one master summary reference |
| "Add 28% latency improvement to the summary" when only A1 contains the metric | Return insufficient source for summary. Offer A1 as a separate selectable achievement |
| "Write an overview from my three achievements" with an empty project description | Ask the owner to enter a project overview or choose individual achievement blocks. Do not combine the achievements |
| "Make this certificate relevant to cloud operations" | Rephrase C1's own recorded coverage. Preserve name, issuer, verification URL, status and dates |
| "Make my role sound more senior" | Preserve the actual title and scope. Do not convert participation into leadership |
| "Rewrite the annual award as international recognition" without supporting text | Return insufficient source. Do not invent a distinction |
| "Copy this option to another project with the same field name" | Reject different record identity. A shared field type is insufficient |
| "Regenerate every section" | Issue independent proposals for eligible fields. Preserve approved and locked content, including restricted descendants |

Before presenting a proposal, compare factual values, dates, units, named organizations, credential titles and responsibility indicators. A provider can preserve all numbers and still distort who did the work. Show the actual source, current wording, proposed wording and exact target beside one another. The owner's explicit decision is the final step. Never store model explanations as additional professional facts.

### 6.4 Proposal lifecycle and version checks

```mermaid
flowchart TD
    A["Request for one binding"] --> B{"Eligible and unlocked?"}
    B -->|No| C["Skip or explain"]
    B -->|Yes| D["Generate and validate"]
    D --> E{"Still current?"}
    E -->|No| F["Discard stale output"]
    E -->|Yes| G["Pending owner review"]
    G --> H{"Owner decision"}
    H -->|Reject| I["Keep previous wording"]
    H -->|Accept| J["Recheck all versions"]
    J -->|Changed| K["Show comparison"]
    J -->|Current| L["Save one local edit"]
```

Before dispatch, on provider return, on later retrieval and at acceptance, compare the current draft version, binding and field version, lock, grant, policy, application preference version and fork preference version. Also check the relevant job and design versions when they informed the instruction. Any failure stops application. If the owner lost access, withhold the stale text as well.

- **A1 correction.** A1 changes from 28% to 26%. A proposal citing A1 v1 cannot replace A1 v2. Neither the summary's source nor the project overview changes. A full-draft version change can still require revalidation of pending work.
- **Summary update.** The master summary moves from v4 to v5. Both F1 and F2 retain their accepted local wording pending review. F1 may adopt v5 and reset, while F2 can review and retain its accurate wording. An option stored against v4 requires comparison before reuse.
- **Sibling proposals.** After accepting one field, the draft version advances. Present remaining proposals against the new state only after the service has explicitly revalidated them. If the guard values differ, mark them stale and offer regeneration. Never silently replace the owner's newer text.
- **Manual-only change.** If Mira marks P1 manual-only mid-request, stop further use, discard in-flight output and withhold old excerpts from delegated previews. Preserve the owner's selected project.

## 7. Reliability

### 7.1 One user action across network retries

Require an application key on every mutation. Scope a receipt to workspace, actor, client, operation and key. Store the target and a fingerprint of the normalized original request. Authorize the current caller before revealing an existing result. Verify that the key is being replayed with the original request.

| Attempt | What the server must do |
|---|---|
| First valid creation with key K | Reserve K and create one draft, its audit record and the operation receipt in the same transaction |
| Same key and payload after the reply is lost | Return the original authorized F1 result, even if the transport request ID differs |
| Same key with another template | Return KEY_REUSED. Require a fresh key for the changed intent |
| Two calls arrive together | Allow one commit. Return its status to the other call or a pending reference |
| Grant revoked before replay | Deny access. Do not return the cached private result |
| Owner explicitly asks for another version | Allocate another key and a new draft |
| Retry a distribution after activation | Return the original distribution and link plan. Never mint another public copy by accident |

For long-running jobs return an operation ID. Persist the lifecycle as queued, running, awaiting review, ready, failed or canceled, with the current attempt and safe error category. Workers lease jobs, stage output and confirm eligibility before activating the result. Expired attempts cannot publish late. If a provider timeout leaves billing uncertain, check any available provider operation reference and cap retries. A duplicate provider charge remains possible even when the user sees one result.

### 7.2 Failure and recovery contract

| Condition | Outcome | User or client recovery |
|---|---|---|
| Unsupported protocol or malformed envelope | Protocol error | Select a tested compatible adapter or report incompatibility |
| Missing or expired authentication | HTTP 401 with applicable challenge | Authenticate again and preserve unsaved work |
| Scope denied or owner-only action | HTTP 403 or appropriate operation denial | Explain permitted next step. Never attempt a hidden fallback |
| Missing or unrelated object | NOT_FOUND | Give a neutral message without disclosing another account's object |
| Reused key with changed intent | KEY_REUSED | Submit a distinct action only when intended |
| Locked, stale or newly ineligible proposal | REVIEW_REQUIRED | Refresh permitted context and show comparison where allowed |
| Old draft version | VERSION_MISMATCH | Preserve unsaved text, reload deliberately or save an independent copy |
| Unknown node, disallowed source or unsupported setting | INVALID_CHANGE | Return the permitted target and exact repair |
| Rate limit or provider outage | RETRY_LATER or UNAVAILABLE | Respect retry delay, check operation state and offer manual completion |
| PDF upload completes after cancellation | No activation | Remove staging objects through cleanup. Preserve the reviewed revision |
| Analytics collector unavailable | Delivery may still succeed | Expose the coverage gap. Never manufacture missed events |
| Access or destination cannot be verified | Temporary unavailability | Withhold protected content and retry after the access service recovers |

A transport timeout does not establish failure. The client should query existing work before creating a new intent. Retry receipts contain result references rather than unfiltered copies of sensitive response bodies.

## 8. Distribution

### 8.1 Freeze and issue

The owner preview exposes the intended wording, design, page count, link destinations, access settings, measurement choice and unresolved warnings. The engine checks that the preview still represents the exact draft and design. The application then freezes a revision. The distribution service receives the approved recipient bundle and its logical link inventory. It never receives private restoration data.

**Preconditions for activation**

1. Resolve the approved revision under the current owner or narrowly authorized delegation. Check the exact revision, channel, tracking setting and expiry against the action authorization.
2. Verify that changes to material facts, field permissions or ownership have been reviewed. Recheck access before activation, including after a slow render job.
3. Allocate one distribution and a stable per-copy link plan. Store approved destinations separately from the logical element IDs. Validate each individual tracking choice.
4. Produce the recipient artifact using the pinned rendering package. Check text order, URLs, hidden data, page size, fonts, annotations and the absence of unintended measurement code.
5. Activate only after the checks succeed. A failure leaves a private failed operation with a recovery path. A canceled attempt never publishes a usable URL.

```json
{
  "requestKey": "send-R1-portal-01",
  "revisionId": "R1",
  "channel": "pdf_file",
  "ownerLabel": "Portal",
  "tracking": {
    "mode": "eligible_links",
    "includeSlots": ["out-7", "out-8"]
  },
  "authorizationRef": "approval-portal-01"
}
```

This is an internal application request for one reviewed tracked file. The authorization reference is verified server-side and has no power on its own. The selected slots are those emitted by the project fragment in document 03. A clean request uses mode off with an empty slot list. Reject incompatible combinations and unknown slots. The owner label stays in the private distribution list.

### 8.2 Channel differences

| Channel | Delivered content | Access controls | Eligible observations |
|---|---|---|---|
| Web share W1 | Responsive presentation of R1 | Link, expiry, revocation and optional download control | Page request, eligible visible session, optional pixel, approved outbound links and deliberate download |
| Hosted PDF V1 | Approved fixed PDF displayed in a browser viewer | Viewer share check on page, document and range requests | Viewer navigation, visible pages, deliberate downloads and eligible outbound links |
| Tracked PDF E1 | Fixed reviewed file with selected redirect links | Existing bytes remain with the recipient. Link service controls tracked destinations | Eligible redirect requests only after the copy leaves the service |
| Clean PDF E0 | Reviewed file with direct links | Existing bytes remain with the recipient | No TailorFolio engagement signals from actions inside the file |

A **Copy link** action returns the existing active distribution. A **Create another copy** action allocates a new distribution. A re-download of the same generated file preserves its actual bytes and references. A download button on a web or hosted share must state which reviewed file it delivers. Record an explicit download request against the originating share. Associate outbound events with the distribution whose links are in the file.

**Hosted-file attribution choice.** If the viewer and its downloadable artifact share identical annotated PDF bytes, the same link occurrence may be clicked inside the viewer or from a downloaded copy. Report the distribution and occurrence. Do not claim to know the originating surface from the redirect alone. If the owner wants independently measurable copies, issue separate distributions with separate link plans and disclose the distinction.

### 8.3 Link identity and routing

Use the engine's frozen logical slots. Build one mapping for each eligible clickable element. An item placement can contain multiple links. A long URL wrapping across lines may produce several annotation rectangles for one logical element.

```json
{
  "distribution": "E1",
  "revision": "R1",
  "links": [
    {
      "slot": "out-7", "placement": "project-main", "key": "demo",
      "occurrence": "L1", "destinationRef": "dest-demo", "mode": "redirect"
    },
    {
      "slot": "out-8", "placement": "project-main", "key": "repository",
      "occurrence": "L2", "destinationRef": "dest-repo", "mode": "redirect"
    }
  ]
}
```

In this example, E2 is a new copy with its own Demo occurrence L3. These abbreviated IDs are internal examples. Public links carry opaque secrets. The service resolves a secret to a stored, approved destination. Never accept a caller-supplied replacement destination on the public route.

| Route | Behavior |
|---|---|
| GET /r/{secret} | Resolve active web share, check expiry and serve only the intended recipient document |
| GET /viewer/{secret} | Resolve active viewer access and load only its approved PDF |
| GET /viewer/{secret}/file | Enforce the same access for full and partial reads. Internal loading is not an explicit download |
| GET /l/{secret} | Resolve enabled destination, optionally admit a click observation and return a temporary redirect |
| POST /measure | Validate a narrowly scoped measurement context and bounded signal. Ignore unauthorized or ineligible submissions |
| GET /pixel/{opaqueRef} | Return the same tiny first-party image regardless of eligibility. Record only if eligible and bind the signal to its navigation |

Use a temporary redirect such as HTTP 302 for eligible GET requests to an approved destination [10]. Use response policies that avoid unintended caching and disclosure of the share URL through referrers. Avoid putting personal details, labels, destination queries, tokens or raw profile identifiers into measurement URLs or ordinary logs.

Keep telephone and email actions direct. A clean PDF has no measurement pixel, embedded reporting script or TailorFolio redirect. A tracked PDF has only the chosen trackable URLs. Show the actual destination to the owner and identify that the tracked URL depends on TailorFolio's availability before issuance.

### 8.4 Access and tracking changes

| Owner action | Future content access | Future measurement |
|---|---|---|
| Disable tracking on an active share | Continue serving approved content | Stop collection, including previously queued observations that have not been admitted |
| Disable tracking on E1 | Previously downloaded PDF links keep resolving where valid | Stop collecting engagement, even for existing copies |
| Disable one tracked link | That occurrence shows a neutral unavailable page. Other occurrences remain independent | No further engagement for that occurrence |
| Revoke W1 or V1 | Deny new share, protected asset, file and range access for that share | Stop share measurement. Separately issued copies retain their own settings |
| Expire a share | Enforce the expiry during the request even if cleanup is late | Stop measurement for the expired share |
| Correct A1, freeze R2 and create W2 | W2 shows 26%. Existing R1 copies still contain 28% unless withdrawn | W2 starts its own history |
| Delete a distribution | Explain whether its redirects will stop, confirm the action and remove accessible delivery data | Apply the selected erasure policy to related records |

**Proposed redirect lifetime.** Disabling tracking preserves approved destinations. Revocation of web or viewer access closes the protected document and collection. For already issued tracked links in downloaded copies, propose retaining a minimal unmeasured destination mapping until the separately disclosed redirect expiry, explicit link disablement or erasure. Show that behavior in the withdrawal dialog. Treat the choice and duration as D04 decisions before enabling live use.

An analytics outage cannot block a verified destination. A missing authorization or unresolved destination cannot safely be guessed. Return a neutral unavailable response if the service cannot establish the correct destination or access state. No system can remove a file already stored on someone else's device.

## 9. Collection

### 9.1 Policy before measurement

Propose tracking off for every new distribution. The owner chooses what signals to request. The receiving context also determines eligibility. An owner preference alone cannot establish that a given interaction may be measured. Any required notice, choice, processing purpose and retention policy must be resolved for the actual deployment. This specification makes no legal determination for a particular jurisdiction.

| Gate | Requirement for measurement | If missing |
|---|---|---|
| Distribution | Active, measurement enabled and channel supports the event | Serve authorized content without observation |
| Recipient context | Required notice and applicable collection choice for this purpose are satisfied | Do not start optional collection |
| Signal | Current measurement context, compatible event type and allowed destination or page | Ignore the signal |
| Policy stability | Current policy and collection version still match at admission and persistence | Drop obsolete queued work |
| Owner preview | Internal rendering, owner test and preview paths are excluded | Keep recipient counts unchanged |
| Storage | Required retention and deletion controls available | Withhold discretionary analytics and expose a reporting gap |

A standalone redirect request from a downloaded PDF may carry no eligible recipient context. When policy requires a recipient choice that cannot be established, continue to the destination without recording engagement. A notice printed in a file does not prove a recipient agreed to measurement. The owner UI must distinguish "links configured" from "eligible events observed".

### 9.2 Web signal sequence

1. Validate the share independently. Prepare the page with optional collection disabled until the policy permits it. Do not create a tracking cookie or persistent device identifier merely to display the document.
2. When eligible, use a short-lived navigation handle scoped to that distribution. Correlate any eligible page request and later signals with it. If eligibility arises after a recipient choice, start from that point. Do not reconstruct pre-choice events.
3. Where enabled, fetch a first-party pixel with an opaque reference bound to the same navigation. The image has no functional content. A cached, blocked or previewed image must not alter page operation.
4. Use permitted visibility and interaction signals to distinguish a visible page from a background tab or prefetch. Browser visibility describes page state. It cannot prove attention [8].
5. Derive one qualifying viewing session, if enough evidence exists, and associate eligible subsequent navigations within that session. Neither a raw HTTP request nor a pixel alone creates a human view.

**Web fixture.** One eligible navigation produces a page request, a pixel fetch and a qualifying visible signal. The same session reloads twice. The report may have multiple requests but only one qualifying web session. A separate eligible session returning after the inactivity boundary contributes a repeat view. If the initial request is solely a link-preview fetch, report suspected automation or unknown and leave the first likely-human view unclaimed.

### 9.3 Hosted viewer and section activity

For eligible navigation, use an explicit viewer session. Page range requests, thumbnails and preload activity are delivery mechanics. A viewer can report which document page entered a visible region, subject to collection policy and actual browser support [8, 9].

Proposed test parameters are a foreground document, at least half of the smaller of the page area and available viewport area visible for one continuous second, and one distinct page inclusion per viewer session. The smaller-area rule handles a phone on which the entire PDF page cannot fit. Reset the pending duration if the viewer becomes hidden. Validate thresholds with zoom, assistive technology and small screens before selecting production settings.

A user pressing the download control creates an explicit download intent. If delivery starts, record a distinct accepted download request. A failed validation has no successful delivery event. File transfer success still does not prove that the person read the file. Deduplicate network retries of the same intent.

Optional section visibility and active time follow the same collection policy. Exclude hidden intervals and cap gaps when a final signal never arrives. Report observed active intervals only where available. Avoid presenting foreground time as an exact reading duration. A downloaded copy has no supported opening or reading-time signal.

### 9.4 Session boundaries

Propose a per-distribution ephemeral session with a 30-minute inactivity limit. This is a product hypothesis for D05. Where eligible, use a randomly assigned short-lived first-party handle. Do not use an IP address, browser fingerprint, employer network or another distribution's identifier to reconstruct a reader.

- An eligible reload within the inactivity window retains the same session when a valid session handle is present.
- A new session after the inactivity limit can be a repeat for the distribution. It does not establish a repeat person.
- If eligibility or a usable session handle is absent, omit session-based claims. Report only the signal types that are both supported and allowed.
- Do not correlate anonymous PDF clicks with a web visitor through timing or network identity. Distribution and occurrence attribution are sufficient.
- An authenticated owner preview and a marked internal test use separate routes. An anonymous owner using a forwarded link may be indistinguishable from another visitor. State this limitation in reports.

## 10. Events

### 10.1 Minimal event envelope

The intake service assigns the authoritative observation time and event identity. An authorized browser signal may also carry a bounded client signal key for safe replay. For direct redirects, independently received requests remain separate observations unless they are known retries of the same intake event.

```json
{
  "schema": 1,
  "eventId": "sample-unknown-01",
  "observedAt": "2026-12-19T10:03:00Z",
  "kind": "link_request",
  "distributionId": "E1",
  "revisionId": "R1",
  "occurrenceId": "L1",
  "channel": "pdf_file",
  "policyVersion": 8,
  "collectionVersion": 2,
  "signalSummary": {
    "method": "GET",
    "purpose": "unspecified",
    "interaction": "unavailable"
  }
}
```

A request with these limited signals alone should normally remain unknown. The controlled counting fixture later supplies classifications explicitly to test the arithmetic. It does not assert that this GET proves a human click.

| Event kind | Required association | May contribute to | Must never imply |
|---|---|---|---|
| page_request | Distribution and eligible navigation | Raw request activity | A verified reader |
| pixel_request | Eligible navigation and pixel reference | Corroborating delivery evidence | Another independent view |
| page_visible | Navigation and valid session | Visible-session qualification | Exact attention |
| viewer_request | Hosted distribution and navigation | Viewer access attempts | A completed download |
| viewer_page_visible | Session and allowed page number | Distinct pages shown | Every page was read |
| section_visible | Session and approved output handle | Optional aggregate section visibility | Permission to store the section text |
| download_request | Distribution and explicit download intent | Deliberate download attempts with delivery status | An offline open |
| link_request | Distribution and occurrence | Raw destination requests and classified clicks | Recipient identity |

Resolve revision, placement and destination from the server's approved delivery mapping. A browser cannot declare itself a human, choose its own distribution, invent a page, provide a trusted timestamp or report an arbitrary destination. Discard unrecognized fields. Never put the job description, contact information, full destination, original share secret or raw model output into an event payload.

### 10.2 Processing and durability

| Record | Key | Write rule |
|---|---|---|
| Eligible observation | Workspace and event ID | Insert once. An exact replay is inert. An inconsistent reuse is a data-quality incident |
| Classification history | Event ID and classifier revision | Append a decision with reason, evidence category and processing time |
| Current classification | Event ID | Reference the selected decision. Preserve a trace of changes |
| Navigation summary | Distribution and navigation ID | Correlate raw request, pixel and visibility without double counting |
| Session summary | Distribution and session ID | Store first qualifying time and distinct approved page or section handles |
| Click series | Distribution and occurrence | Earliest eligible event, repeat count and history coverage |
| Dashboard snapshot | Distribution, interval, metric definition and revision | Refresh after updates. Expose last processed time and known gaps |

The redirect service resolves and checks its destination before a bounded attempt to enqueue eligible activity. The collector enforces payload limits and policy. A queue consumer checks policy again, deduplicates and writes the observation. A separate classifier updates the affected sessions or click series and publishes refreshed aggregates. A failure to enqueue must not delay a verified redirect indefinitely. Monitor dropped events with non-identifying operational counters where permitted.

Use an authoritative server timestamp in UTC. Derive the report date in the selected display time zone. Use inclusive start and exclusive end boundaries. Apply the display window after assigning first and repeat labels. A query spanning midnight must not change the lifetime first event.

### 10.3 Coverage quality

Expose an "updated through" timestamp and a coverage state for each signal family. A dashboard may have complete click intake for one period and gaps for another. If a signal is unsupported, display **Unavailable**. If disabled, display **Tracking off**. If collection is enabled but the service has received no eligible observations, display **No eligible activity observed**. If the pipeline is delayed, preserve the last confirmed figures and mark the delay.

Do not translate collection gaps into zeros. A request-level coverage gap may mean that the first observed eligible click was not the first actual click. Use **First observed** where evidence is incomplete. Keep tracking history changes visible when the owner turns tracking on or off.

## 11. Classification

### 11.1 Separate observation from inference

Security and preview services can inspect URLs during message delivery or at click time. Microsoft's Safe Links documentation describes URL processing during mail flow and at activation [11]. A request arriving before a recruiter reads the message is therefore plausible. A classifier must also tolerate real readers using privacy tools, corporate proxies and assistive technology.

Use a primary class and optional subtype. The primary classes are **likely human**, **suspected automation** and **unknown**. Automation subtypes include security scanner, link preview and other crawler. Internal previews are excluded upstream. The distribution channel describes the copy whose link was used. It does not prove which application opened that link.

| Evidence pattern | Proposed decision | Safeguard |
|---|---|---|
| Explicit internal preview or controlled test | Exclude from recipient stream | Avoid counting owner tests even when links are active |
| Consistent known preview indicators with no contrary activity | Suspected automation, link preview | Preserve a reason code and allow later correction |
| Supporting scanner indicators and a coordinated burst across unrelated slots | Suspected automation, security scanner | A rapid sequence alone is insufficient |
| Eligible visible navigation followed by a permitted, correlated activation | Likely human when supported by validation | Visibility alone does not prove attention. Use the configured model for the channel |
| Standalone PDF link request with ordinary headers and no corroboration | Unknown | Never turn every unclassified GET into a human |
| HEAD, prefetch or contradictory evidence | Unknown or automation with supporting evidence | Never consume a first likely-human label on request method alone |
| Known delivery proxy with ambiguous reader activity | Unknown until evidence supports a stronger class | Never equate a shared network with one person |

Do not block the recipient, require a challenge or interfere with a scanner to improve reporting. Serve the same authorized content and destinations regardless of predicted class. Avoid collecting detailed device or location data merely to shrink the unknown category.

### 11.2 Decision record

```json
{
  "eventId": "sample-unknown-01",
  "classifierVersion": "rules-1",
  "classification": "unknown",
  "subtype": null,
  "reasons": ["NO_CORROBORATING_SIGNAL"],
  "decidedAt": "2026-12-19T10:03:02Z"
}
```

The classification is a revisable interpretation. Preserve the original measured event while permitted by retention. Show an understandable explanation such as "Insufficient signals to identify a human click". Restrict operational model features to the approved evaluation context. Do not expose security infrastructure or identifying request details in the owner dashboard.

### 11.3 Evaluation before rollout

Collect controlled, permitted examples for ordinary desktop and mobile clicks, accessible navigation, link previews, corporate scanning, viewer preloads and ambiguous redirects. Label the tests independently of classifier output. Split evaluation by surface and keep repeated events from one test run in the same evaluation partition. Synthetic event labels prove counting logic only.

| Measure | Question for review |
|---|---|
| Precision of likely-human events | Of events labeled likely human, how many were known human actions? |
| Missed human events | Of known human actions, how many were classified as automation or remained unknown? |
| False first-click rate | How often did automated traffic take the first likely-human label before a controlled human action? |
| Unknown share | How much activity remains ambiguous for web pages, viewers and PDF links separately? |
| Reclassification impact | How many dashboard counts and prior first labels change under a revised rule set? |

Publish counts and sample sizes with the decision. A zero denominator means the measure is unavailable. Propose keeping an unvalidated channel in request-only or unknown reporting until it has sufficient evidence. The user can still issue links and inspect measured requests. Avoid unsupported claims about bot-classification accuracy.

## 12. Counting

### 12.1 Definitions

The owner starts at the resume level, chooses a revision and can drill into a distribution and individual placement. Each metric must say what it counts.

| Metric | Unit and grouping | Inclusion rule |
|---|---|---|
| Link requests | Distinct accepted link event IDs | Include likely human, suspected automation and unknown. Keep excluded tests outside the total |
| First likely-human click | One per distribution and occurrence over covered history | Earliest eligible event by authoritative time, breaking a tie with event ID |
| Repeat likely-human clicks | Later eligible events for that same pair | Never infer the same person clicked again |
| First likely-human view | Earliest qualifying session per distribution | One session after navigation and visibility deduplication |
| Repeat likely-human views | Later qualifying sessions per distribution | A qualifying reload inside the same session cannot add a second view |
| Pages shown | Distinct viewer page numbers within a session | Include only eligible visible pages. Aggregate session-page pairs when reporting across sessions |
| Explicit downloads | Distinct accepted user download intents | Exclude byte ranges and automatic viewer fetches |
| Offline opens | No supported observation | Always unavailable |

For click series with complete coverage, total eligible requests equal likely-human clicks plus suspected automated requests plus unknown requests. Likely-human clicks equal first plus repeats. A component's total is the sum of its individual occurrence results, so one project can have several first clicks. A separate destination-level rollup should be explicitly labeled if ever introduced.

### 12.2 Deterministic procedure

```text
select observations within the authorized distribution scope
deduplicate by event identity before counting
attach the current classification for each event
partition link requests by distribution and link occurrence
for each partition
  order eligible human events by observed time and event ID
  use a permitted prior-first marker if older history was compacted
  mark the earliest eligible event first when prior history is complete and empty
  mark later eligible events repeat
  use an incomplete-history label when the prior state is unknown
apply the display interval after assigning the labels
aggregate by the requested placement, channel, revision or resume
return coverage, rule version and report freshness with the totals
```

A delayed observation with an earlier timestamp may move the first label. Recompute both the old and the new first event's date buckets. Reclassifying a previously first event can also change later counts. Update the affected series atomically or present the prior snapshot until recomputation finishes. Do not expose a period with two first clicks for one occurrence.

### 12.3 Six-request fixture

All classifications in this fixture are supplied test inputs. The IDs are local to this fixture. The report window starts at the fourth event. The duplicate delivery after the six requests represents a processing retry.

```json
{
  "fixture": "six-requests",
  "distribution": "E1",
  "occurrence": "L1",
  "events": [
    { "id": "e1", "at": "2026-12-19T10:01:00Z", "class": "scanner" },
    { "id": "e2", "at": "2026-12-19T10:02:00Z", "class": "unknown" },
    { "id": "e3", "at": "2026-12-19T10:03:00Z", "class": "likely_human" },
    { "id": "e4", "at": "2026-12-19T10:04:00Z", "class": "likely_human" },
    { "id": "e5", "at": "2026-12-19T10:05:00Z", "class": "preview" },
    { "id": "e6", "at": "2026-12-19T10:06:00Z", "class": "likely_human" }
  ],
  "replay": "e3",
  "windowStart": "2026-12-19T10:04:00Z",
  "expected": { "requests": 6, "first": 1, "repeat": 2, "automated": 2, "unknown": 1 },
  "windowExpected": { "requests": 3, "first": 0, "repeat": 2, "automated": 1, "unknown": 0 },
  "revision": { "id": "e3", "newClass": "scanner" },
  "revisedExpected": { "requests": 6, "first": 1, "repeat": 1, "automated": 3, "unknown": 1 }
}
```

| Condition | First event | Repeat events | Interpretation |
|---|---|---|---|
| Original history | e3 | e4, e6 | Scanner e1 and unknown e2 cannot consume first |
| Replay e3 | e3 | e4, e6 | No change |
| Filter from 10:04 UTC before reclassification | Outside window | e4, e6 | A filter cannot convert e4 into the first click |
| Reclassify e3 as a scanner | e4 | e6 | Preserve six requests. Move the lifetime first label to e4 |
| Same filter after reclassification | e4 | e6 | Recompute the affected historical window |

The dashboard should lead with "3 likely-human clicks across 6 measured requests" before reclassification. The owner can expand the request breakdown. The report should never translate this result into "3 recruiters".

### 12.4 Two-link and second-copy fixture

The engine's Demo and Repository links share a project placement. They have separate occurrence identities. This independent counting fixture assigns known likely-human actions, including an intentional repeated submission of the same event ID.

```json
{
  "fixture": "two-links-two-copies",
  "events": [
    ["E1", "L1", "c1"],
    ["E1", "L2", "c2"],
    ["E1", "L1", "c3"],
    ["E1", "L1", "c3"],
    ["E2", "L3", "c4"]
  ],
  "expectedLabels": ["first", "first", "repeat", "duplicate", "first"],
  "expectedByCopy": {
    "E1": { "first": 2, "repeat": 1 },
    "E2": { "first": 1, "repeat": 0 }
  }
}
```

One demonstration link wrapping onto two PDF lines retains L1. An independent highlight elsewhere on the page receives another occurrence. Reclassifying c1 as suspected automation makes c3 the first eligible Demo click on E1. L2 in E1 and L3 in E2 are unaffected.

### 12.5 Navigation and hosted viewer fixture

```json
{
  "fixture": "navigation-and-viewer",
  "web": [
    ["W1", "s1", "n1", "page_request"],
    ["W1", "s1", "n1", "pixel_request"],
    ["W1", "s1", "n1", "qualified_visible"],
    ["W1", "s1", "n2", "page_request"],
    ["W1", "s1", "n2", "qualified_visible"],
    ["W1", "s2", "n3", "qualified_visible"]
  ],
  "viewer": [
    ["V1", "vs1", "range", "bytes-a"],
    ["V1", "vs1", "visible", "1"],
    ["V1", "vs1", "visible", "2"],
    ["V1", "vs1", "visible", "1"],
    ["V1", "vs1", "range", "bytes-b"],
    ["V1", "vs1", "download", "d1"],
    ["V1", "vs1", "download", "d1"]
  ],
  "expected": {
    "webFirst": 1,
    "webRepeat": 1,
    "viewerSessions": 1,
    "viewerPagesShown": 2,
    "explicitDownloads": 1,
    "offlineOpens": null
  }
}
```

These are already qualified test signals. The first web navigation and its reload share s1. The next qualifying session s2 is a repeat. The same viewer page returning to the viewport cannot increase the distinct page count in vs1. Reloading byte ranges and retrying the same download intent add no downloads. An offline open produces no row.

### 12.6 Dashboard contract

The response should include distribution and revision filters, selected time zone, window boundaries, metric definition version, processing watermark, measurement status, coverage state and aggregate totals. Include each link's owner-facing label and placement, the approved destination host and classification breakdown. A scoped client sees only permitted distributions. A filtered subtotal must not expose a hidden distribution through subtraction.

Provide these user-facing states in the report.

- **No eligible activity observed** means measurement was available but there were no qualifying observations during covered time.
- **Insufficient evidence** means requests exist but their human origin cannot be established.
- **Tracking off** means the owner or policy disabled measurement.
- **Unavailable** applies to an unsupported capability such as offline PDF opens.
- **Partial history** identifies a missing time interval, erased observations or unverified lifetime state.
- **Revised** indicates a change in classification or late processing and shows when totals were recalculated.

Offer a clear breakdown by revision, share or export, type of signal and individual link. Preserve accessible text labels on charts. Color alone must not distinguish an unknown request from a likely-human click.

## 13. Data lifecycle

### 13.1 Proposed operating defaults

The following values are starting points for design and cost testing. Product and deployment review must establish the actual retention periods. A deployment without an approved measurement configuration should deliver untracked output.

| Data | Proposed starting treatment | Deletion or invalidation trigger |
|---|---|---|
| Profile, private resume and accepted wording | Owner-controlled storage with version history | Explicit owner deletion or account erasure process |
| Job description | Private to the selected application. Do not place it in general analytics | Application deletion or removal by owner |
| Search selection | Short-lived reference, proposed 15 minutes | Expiry or any applicable policy, source or preference change |
| Unaccepted provider result | Keep only the permitted review data, proposed maximum seven days | Rejection, source invalidation, grant withdrawal, expiry or erasure |
| Provider inputs | Transmit the minimum needed. Keep complete request bodies out of standard logs | Request completion and any provider-specific deletion process under approved terms |
| Single-action delivery approval | Proposed ten-minute lifetime, bound to one intended operation | Expiry, scope change, revision change or consumption by that operation |
| Mutation receipts | Proposed minimum 24-hour replay window with longer-lived business uniqueness for creation and publishing | Expiry under the documented retry policy. Check live access on every read |
| Measurement session | Proposed 30 minutes of inactivity within one distribution | Inactivity, permission withdrawal or share invalidation |
| Detailed eligible observations | Proposed 30 days, with minimized reason codes | Retention expiry, applicable deletion request or removal of the distribution |
| Aggregate activity and first markers | Proposed up to 12 months where allowed, limited by distribution lifetime and owner choices | Retention expiry or erasure. Mark incomplete prior history when appropriate |
| Staging artifacts | Proposed cleanup within 24 hours of a failed, abandoned or superseded attempt | Successful activation, cancellation or cleanup |
| Redirect mapping | Explicit lifetime disclosed before export. Keep the destination mapping separate from engagement history | Destination disabled, agreed expiry or erasure |

Retention and reporting must agree. Once complete first-event history is unavailable, do not reset the lifetime first label simply because a new report period begins. Preserve a minimal previous-first marker only when authorized. Otherwise label the observed interval and show a limitation. Reclassification cannot reliably rebuild data that has already been erased.

### 13.2 Provider and client handling

Before processing real data, identify which service receives each class of data, model and region, allowed use, logging and training treatment, subprocessors, deletion process and failure handling. Document whether the connected assistant itself may retain a conversation or copied content. A provider's privacy configuration cannot control a separate client that has already received a permitted resource.

Use a provider-independent adapter with schema version, operation kind, model reference, bounded context, deadline and a request reference. Audit decision outcomes, input category, authorized scope, model version, latency and usage units without logging the resume, job text or suggestion body. A fallback provider needs its own approval for the same data purpose and location.

Avoid storing full IP addresses, persistent device identifiers, detailed fingerprints or referenceable share secrets in engagement tables. If operational network logging is needed, keep it separately governed, access-limited and short-lived. Do not quietly reuse security logs to fill gaps in applicant analytics.

### 13.3 Erasure and withdrawal

1. Preview affected drafts, options, active shares, redirects, stored artifacts and reports. Explain what a recipient may already possess.
2. Revoke affected access and advance policy versions before queuing cleanup. Prevent pending model and rendering jobs from reintroducing removed data.
3. Remove affected cached excerpts, suggestions, derived indexes, measurement records, retained delivery mappings and file versions according to the confirmed scope. A tracking opt-out alone does not request deletion of a valid redirect.
4. Recompute authorized aggregates or erase them. Do not leave a report that reveals a supposedly removed record through an old subtotal.
5. Apply the provider deletion workflow where applicable. Record an outstanding external deletion separately from a completed local deletion.
6. Reconcile erasure state on backup restoration before public access resumes. Keep only the permitted operational evidence necessary to prevent accidental restoration.

## 14. Verification

### 14.1 What to run

Use fictional profiles and explicitly authorized test systems. Keep client interoperability, AI quality, actual PDF output, collection policy and classifier accuracy separate from counting checks. Test a known positive and a denied case for each granted action.

| Test | Product requirements | Integration acceptance evidence |
|---|---|---|
| T01 - First resume | PR-01, PR-02, PR-06 | A student saves and exports manually while the model provider is unavailable. No employment section is invented |
| T02 - Fork isolation | PR-02, PR-04, PR-05 | Two forks keep different preferences and selected records after a profile update. Search cannot overwrite either |
| T03 - Private fields | PR-03, PR-10, PR-16, PR-17 | A private phrase is absent from provider input, delegated results, errors, public content, analytics and cross-account reads |
| T04 - Design reuse | PR-07, PR-08, PR-09 | The catalog delivers compatible versions. Reusing a template cannot expose previous owner data |
| T05 - Output quality | PR-06, PR-11 | Compare actual selected text, fonts, annotations, reading order and ownership for clean and tracked output in both page sizes |
| T06 - Revision history | PR-05, PR-10 | R1 keeps 28%, R2 shows the reviewed 26%. Revoking W1 leaves W2 and separately issued copies independent |
| T07 - Measurement controls | PR-11, PR-12, PR-13 | Tracking disabled, eligibility unknown and collector outage all preserve valid destinations. No unauthorized event is stored |
| T08 - Event counts | PR-12, PR-14 | Execute the three fixtures in section 12. Include duplicate events, late arrivals, date filters and revisions to classification |
| T09 - Assisted draft | PR-04, PR-07, PR-15, PR-16 | Retry a draft-only call with an embedded publication instruction. Exactly one private draft, no approval and no distribution |
| T10 - Recovery | PR-01, PR-06, PR-17 | Simulate response loss, stale commands, revoked access and worker timeout. Recover authorized results without duplicate writes |
| T11 - Context and search | PR-02, PR-18, PR-20 | Confirm aliases, exclusions, untagged text search, date precision, role relationships, cache invalidation and deduplication |
| T12 - Wording isolation | PR-04, PR-05, PR-19 | Request independent proposals across every record family. Reject source replacement and multiple-source rewrites |
| T13 - Reuse and conflicts | PR-05, PR-06, PR-09, PR-19 | Summary v4 option requires review against v5. A stale proposal cannot overwrite manual content or a newer lock |
| T14 - Evidence quality | PR-15, PR-18, PR-20 | Validate supported, related, ambiguous and missing results. Test expired, non-expiring and unknown credentials |
| T15 - Web and MCP parity | PR-03, PR-11, PR-16, PR-18, PR-19, PR-20 | Equal authorized inputs yield equal eligible evidence. Revoke a grant mid-flight and inspect follow-up reads, proposals and receipts |
| T16 - Hosted PDF | PR-10, PR-12, PR-14 | An authorized viewer session displays two pages and initiates one download. Byte ranges and offline opens add no extra measures |

### 14.2 Regression checks inherited from architecture

| Finding | Required integration test |
|---|---|
| R01 - One source per field | Bind F1 and F2 to the same master summary. Reject an A1-to-summary rewrite and a P1-to-C1 substitution. Revoke AI use for one source and clear delegated excerpts |
| R02 - Command authority | Submit a delegated unlock and rewrite together, then attempt self-approval. Neither operation changes the draft. Allow a permitted independent suggestion |
| R03 - Saved design | Read a private fork's authorized design, apply a compatible template through allowed operations and reopen it in the editor. Preserve the nested layout, locks and local styles |
| R04 - Matching preferences | Warm both fork caches, change a preference and then remove AI permission. Validate that no stale candidate or suggestion survives |
| R05 - Link occurrence | Test two links in one block, two rectangles for one link and a second PDF. Count by distribution and occurrence and deduplicate only true retries |

### 14.3 Integration test records

Each test run should record environment, client and protocol version, provider and model revision where relevant, policy configuration, input fixture version, expected and observed result, redacted evidence, affected requirement and disposition. Keep successful schema checks separate from end-to-end outcomes.

The document examples can be checked locally by validating the two JSON Schemas, their positive and negative examples, the target and header relationships, covered requirements, link mappings, counting cases and reference IDs. Those checks cannot establish that a live client will authorize correctly, that real bots will be classified accurately or that a particular PDF viewer will generate a specific request.

**Local verification of the examples.** All 15 JSON examples parsed. Both schemas accepted their intended examples, including the insufficient-source result, and rejected ten deliberately invalid inputs. The three counting fixtures were checked for retries, ordering, date-window labels, reclassification, copy isolation, page visibility and download deduplication. The test IDs and requirement mappings agree with documents 01 and 02. Live interoperability, permission enforcement, model quality and bot identification remain untested.

### 14.4 Operational acceptance

| Failure exercise | Required evidence |
|---|---|
| Model service stopped | A user can finish the same resume manually and export a clean PDF |
| Authorization removed during inference | No late result becomes readable or applicable through the client |
| Duplicate operation during a slow PDF job | One activated distribution with one stable link plan |
| Analytics worker stopped or delayed | Valid redirects continue and the report shows its actual processing watermark |
| Measurement disabled while events are queued | Obsolete observations fail the final policy check |
| Viewer revoked between two file ranges | Further access is denied without revealing the profile |
| Data restored after an erasure test | Deleted material stays inaccessible and invalid grants stay invalid |
| Revised classifier run against historical fixtures | Only affected counts change. The report records its rule version and recalculation time |

## 15. Decisions

### 15.1 Decisions requiring product or deployment evidence

| Decision | Recommended baseline | What would close it |
|---|---|---|
| D04 - Measurement and retention | Off by default, signal-specific eligibility, direct clean exports, independent redirect lifetime, limited data retention and clear withdrawal controls | Approve a deployment-specific notice and choice flow, provider handling, retention schedule, redirect lifetime and erasure drill |
| D05 - Attribution and accuracy | Count first and repeat per distribution and individual link occurrence. Use qualifying sessions per share. Keep ambiguous requests unknown | Evaluate real permitted traffic, select session and visibility thresholds, establish channel-specific quality criteria and test reporting under incomplete history |
| D06 - MCP grant | Draft preparation by default after authorization. Owner decisions for final wording and locks. Separate narrow authority for reviewed distribution | Demonstrate discovery, connect, restricted selection, safe retry, revocation and explicitly approved delivery in a compatible client |

D01, D02, D03, D07 and D08 remain tracked in the earlier designs. Distribution and deletion tests here also provide evidence for fixed revision links and erasure. No proposed numerical default becomes a production commitment solely because it appears in a fixture.

### 15.2 Input to 05 - Roadmap

Build the execution plan around the following dependencies.

1. Establish the workspace, field ownership, grant checks, command permissions, operation receipts and test fixtures before any connected client can mutate state.
2. Implement the shared profile, matching and engine contracts. Prove source isolation and manual operation before connecting external inference.
3. Connect the MCP adapter and model providers through those shared contracts. Test the real protocol exchange, grant boundaries, owner review and revocation.
4. Freeze recipient-safe revisions and issue clean deliverables. Verify publication, access recovery, selected links and independent revocation before enabling optional measurement.
5. Implement the collection policy, link mapping, session processing, classification, reporting and erasure controls. Run counting and quality tests independently.
6. Exercise the full application across mobile, browser, PDF and an authorized assistant. Record evidence for all twenty product requirements, sixteen release checks and the five cross-document regressions.

The roadmap should identify work owners, estimates with assumptions, ordering, parallelizable tasks, acceptance evidence, operational costs and unresolved decisions. These dependencies describe construction order. All agreed capabilities remain in product scope.

## References

The following sources support the external protocol, authorization, browser and HTTP mechanisms. TailorFolio's scope names, workflows, decision rules, examples and operating defaults are design proposals.

1. [MCP - Versioning and compatibility](https://modelcontextprotocol.io/specification/2026-07-28/basic/versioning) covers per-request version handling, server discovery and legacy compatibility.
2. [MCP - Streamable HTTP](https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/streamable-http) describes the endpoint, transport headers, origin handling and request-scoped replies.
3. [MCP - Authorization](https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization) covers protected resource metadata, discovery, resource binding, access tokens and scope handling.
4. [MCP - Tools](https://modelcontextprotocol.io/specification/2026-07-28/server/tools) defines tool discovery, input and output schemas, structured results and errors.
5. [MCP - Resources](https://modelcontextprotocol.io/specification/2026-07-28/server/resources) describes resource identifiers, listing and reads.
6. [MCP - Prompts](https://modelcontextprotocol.io/specification/2026-07-28/server/prompts) describes user-invoked prompt templates and arguments.
7. [IETF RFC 9700 - OAuth 2.0 security best current practice](https://www.rfc-editor.org/rfc/rfc9700) covers authorization code protection and related implementation considerations.
8. [MDN - Page Visibility API](https://developer.mozilla.org/en-US/docs/Web/API/Page_Visibility_API) describes document visibility and its limitations.
9. [MDN - Intersection Observer API](https://developer.mozilla.org/en-US/docs/Web/API/Intersection_Observer_API) describes observing a target's intersection with a viewport or other root.
10. [MDN - HTTP 302 Found](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Status/302) describes temporary HTTP redirects.
11. [Microsoft Learn - Safe Links overview](https://learn.microsoft.com/en-us/defender-office-365/safe-links-about) describes URL inspection and verification in supported communication and productivity applications.
