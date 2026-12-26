# TailorFolio
## 03 - Resume engine

**Design proposal 1.0 - 19 December 2026 - Based on Product 1.1 and Architecture 1.1**

**The core rule is one master field per tailored field.** Mira can use two versions of her summary, both linked directly to her master summary. Switching from a single column to a sidebar changes where the summary appears. It never changes which text she wrote, which source she accepted or whether she locked it.

The engine takes a saved resume, the design it uses and the caller's permissions. It produces a preview, reports problems and prepares a reviewed document for web or PDF delivery. The engine owns how selected content is assembled. The application owns who can edit, approve and distribute it. An AI assistant uses the same catalog, commands and validation.

This is a specification for the full product. Concrete IDs, sample text, token values and measured-height inputs are illustrative. Sections 11 and 14 distinguish arithmetic examples from checks that require a working renderer.

### Reading guide

| Question | Sections |
|---|---|
| What is the engine responsible for? | [1. Boundaries](#1-boundaries), [2. Components](#2-components) |
| How does it remember what the user meant? | [3. Identity](#3-identity), [4. Saved design](#4-saved-design), [5. Wording](#5-wording) |
| How do I reuse a design without copying someone's data? | [6. Themes](#6-themes), [7. Templates](#7-templates) |
| How are edits and permissions enforced? | [8. Editing](#8-editing), [9. Resolution](#9-resolution) |
| How does the same resume reach a browser and a PDF? | [10. Rendering](#10-rendering), [11. Pagination](#11-pagination), [12. Distribution](#12-distribution) |
| How do we change the engine and verify it? | [13. Compatibility](#13-compatibility), [14. Verification](#14-verification), [15. Handoff](#15-handoff), [References](#references) |

## 1. Boundaries

### 1.1 What must survive a design change

Start with a concrete acceptance case. Mira has a locked project overview, a hidden certificate description, a link label written for this application and a custom heading color. She switches layouts, changes fonts, reopens the draft on a phone and exports it. All four choices must survive. If a template has no place for her certificate, show it under **Needs placement**. Never delete the certificate or quietly show its hidden description.

| User action | State allowed to change | State preserved |
|---|---|---|
| Rewrite the summary | Local wording for the selected summary | Master summary, other forks, accepted source identity and design |
| Reorder two achievements | Ordered child references in the design | Individual bullet IDs, wording and source versions |
| Switch a project to compact mode | Component variant and measured geometry | Selected fields, captions, links and locks |
| Change a company theme | Pinned theme and approved local style changes | Content, structure and other resumes |
| Apply a template | Planned layout and placement mapping, optionally theme | Selected facts, local edits, hidden fields and unresolved items |
| Save a revision | New immutable restoration and delivery data | Existing published revisions and drafts in other applications |
| Create another tracked PDF | Distribution and link identities | Reviewed text, resolved styles and approved destinations |

### 1.2 Processing stages

```mermaid
flowchart TD
    A["Saved draft and design"] --> B["Check actor and versions"]
    C["Pinned registry and themes"] --> B
    B --> D["Validate tree and bindings"]
    D --> E["Resolve eligible fields"]
    E --> F["Expand blocks and styles"]
    F --> G["Ordered semantic document"]
    G --> H["Owner preview and diagnostics"]
    G --> I["Recipient content only"]
    I --> J["Responsive web view"]
    I --> K["Measure and paginate"]
    K --> L["Print preview and PDF"]
    B --> M["Authorized assistant view"]
```

An assistant view runs its own permission-filtered validation and resolution. It cannot use an owner preview as input. An assistant may receive a warning that its view is partial without receiving the omitted text. The owner remains responsible for the final recipient preview.

### 1.3 Public operations of the engine

| Operation | Inputs | Result |
|---|---|---|
| Describe catalog | Caller permissions and registry version | Allowed component IDs, variants, input types, child rules, token controls and supported output modes |
| Validate design | Candidate tree, pinned schemas, allowed bindings | Structured issues, affected nodes and suggested repairs |
| Plan template change | Current draft and target template version | Proposed tree, mapping, unplaced items, visual changes and review requirements |
| Resolve document | Consistent versioned input, purpose, current authorization | Semantic content for that purpose and permitted diagnostics |
| Measure and paginate | Recipient-safe content, print settings, pinned fonts and assets | Ordered page fragments, overflow findings and measurement identity |
| Prepare revision | Reviewed draft, approved dependencies and validated print plan | Separate restoration bundle, recipient bundle and logical link inventory |
| Prepare distribution | Frozen recipient bundle and authorized delivery plan | Render inputs for the selected channel, with permitted destinations |

These operations do not select a different job, infer a new career claim, update the master profile or decide to publish. The server loads the authorized input. Rendering code receives data and has no profile database connection.

## 2. Components

### 2.1 Catalog and composition

Use a versioned component catalog shared by the editor, template designer, web renderer, print worker and MCP adapter. Each registration pairs a serializable definition with a trusted implementation shipped with the renderer. A saved design may reference a registered definition. It cannot supply executable code, arbitrary expressions or remote scripts.

| Family | Examples | Reuse rule |
|---|---|---|
| Primitives | Text, Heading, Icon, Image, Link, Divider, Spacer, Badge | Accept typed values or approved tokens. Emit semantic text or decoration as appropriate |
| Small combinations | DateRange, ContactItem, LinkGroup, BulletList, SkillTag, Location | Own separators, grouping and optional-value behavior |
| Record blocks | SummaryBlock, ExperienceBlock, Achievement, ProjectBlock, EducationBlock, CertificateBlock, SkillGroup, CustomEntry | Consume a typed item and explicit selected field slots |
| Sections | ProfileHeader, Section, EmploymentList, ProjectList, CertificateList | Own headings, repeated blocks, gap rules and empty-section collapse |
| Layout | Document, PageLayout, Stack, Columns, Column, Sidebar, RunningHeader, RunningFooter | Own order, dimensions and flow. A PageLayout sets page rules. Content determines page count |
| Styling | ThemeProvider | Apply an inherited group of tokens to a document or allowed subtree without introducing resume text |

A composite block expands into smaller components. A compact experience block might emit a heading, an employer and date row, role text and a bullet list. Its compact variant uses the same resolved fields as its standard variant. Adjacent title and employer strings remain distinct values even if they share a line.

### 2.2 Example registration

The following is the proposed serializable definition for a project. The API can generate an editor control or tool description from it. The renderer maps the type and exact version to its trusted implementation. Here, `requiredWhenVisible` applies to an included project block. An incomplete private record may still be saved.

```json
{
  "type": "ProjectBlock",
  "version": 2,
  "family": "record",
  "itemKind": "project",
  "variants": ["standard", "compact", "highlight"],
  "defaultVariant": "standard",
  "fields": {
    "name": { "type": "text", "class": "fact", "requiredWhenVisible": true },
    "overview": { "type": "text", "class": "descriptive" },
    "dates": { "type": "dateRange", "class": "fact" },
    "technologies": { "type": "skillRefs", "class": "fact" }
  },
  "childSlots": {
    "contributions": { "accept": ["Contribution", "Achievement"], "min": 0 },
    "links": { "accept": ["Link"], "min": 0 }
  },
  "settings": {
    "datePosition": { "enum": ["inline", "below"], "default": "below" },
    "linkStyle": { "enum": ["text", "iconAndText"], "default": "text" }
  },
  "tokens": ["heading.color", "body.font", "gap.item", "link.color"],
  "empty": "collapse",
  "breaks": { "keepTitleWithFirstContent": true, "splitAt": ["child", "line"] },
  "outputs": ["web", "pdf"]
}
```

The catalog's field class is an upper limit on editing. The source definition can impose tighter restrictions. A template cannot turn an official credential title into a rewritable field, even if both values are strings. A slot accepting an achievement requires a real, permitted relationship to that project. A bullet attached to employment alone cannot appear as an achievement of an unrelated project.

**Adding a component.** Register its type and immutable version, property schema, compatible slots, supported purposes, token dependencies, semantic expansion, break policy, migration and test examples. Supply an empty, ordinary, long and restricted case. A component without a compatible print representation cannot enter a design that promises PDF export. Report incompatibility during selection.

### 2.3 Record families and field behavior

| Block | Individually editable wording | Protected or selection-only facts | Behavior when optional fields are missing |
|---|---|---|---|
| ProfileHeader and SummaryBlock | Headline, summary, contact labels | Name, actual email, phone and destinations | Remove empty contact separators and omit an absent summary |
| ExperienceBlock | Role overview and each responsibility or achievement | Employer, official title, dates, contribution scope and figures | Keep a valid role without requiring bullets |
| ProjectBlock | Overview, subtitle, contribution text, outcome and link labels | Identity, dates, collaborators, actual technologies, results and URLs | Remove empty link group and spacing |
| CertificateBlock | Description, covered topics and assessment summary | Official name, issuer, validity, ID and verification URL | Omit unavailable badge, ID or verification icon. Missing expiry means unknown |
| EducationBlock | Coursework, thesis summary and learning outcomes | Institution, credential, dates, grades and completion | A standalone degree may be the first section |
| SkillGroup and LanguageList | Group label, approved display terms and supporting examples | Skill identity, language, actual usage and proficiency | Omit a missing level. Never infer a rating from layout |
| AwardBlock and PublicationBlock | Significance, abstract and contribution | Award title, publisher, authorship, date and identifier | Keep citation punctuation conditional on visible fields |
| VolunteerBlock and CustomEntry | Duty, impact, heading and declared descriptive fields | Organization, recorded role, dates and declared factual fields | Preserve meaning when an optional label disappears |

A number embedded in a sentence is still a fact. The engine can compare known numeric values and references, but a human must check changes to meaning. A template may display two separate facts together using punctuation. The editor must preserve separate edit targets.

### 2.4 Empty states and validation

- An optional slot with no value emits nothing. Insert separators only between surviving siblings. Remove padding and dividers belonging to an empty group.
- An intentionally hidden item remains in the draft. Collapse its visual space and exclude its text from recipient markup, accessibility labels and PDF annotations.
- A section with no visible records omits its heading, associated spacer and divider. An owner may see an editor affordance to add a record.
- A selected record missing a required fact produces a repair issue on the owner's draft. Do not quietly drop the selected record to make validation pass.
- A selected component with an unavailable implementation version stays recoverable. Preserve the design, show the incompatible node and offer a preview of a supported migration.

## 3. Identity

### 3.1 Separate content, location and output

A moving block, a second copy of the same caption and a second PDF all have different identity needs. Bind text to the field. Bind layout to the node. Bind a click to a distribution and link occurrence.

| Identity | Example | Lifetime |
|---|---|---|
| Source field | P1 / overview / v3 | Stable record and field across forks. The accepted version changes only through review |
| Draft item | project-F1 | One selected record within a resume. May appear in several placements |
| Field binding | project-F1 / overview | Exactly one master field for this tailored value |
| Node | p-main | One structural instance in the active design. Stable when moved |
| Placement | project-main | A use of a draft item in the layout. A second highlight gets a separate placement |
| Link slot | project-main / demo | One logical link in that placement. Different from project-main / repository |
| Fragment | p-main / part 2 | Temporary piece in one pagination plan. Never an editing key |
| Revision | R1 | Frozen content and dependencies with a separate private restoration record |
| Occurrence | E1 / L1 | A published clickable element in one distribution. Assigned during delivery |
| Event | c1 | One measured request. Reprocessing the same ID cannot add another click |

Scope all references to their authorized workspace and draft. The abbreviated IDs make the examples readable. The server assigns and validates actual IDs. A list index, the text of a label, a URL and a page number are poor edit keys because normal editing can change them.

### 3.2 Shared wording and placement-specific captions

Suppose Mira places P1 in both a one-line highlight and a full project section. Both use the same draft item and master overview. The highlight may override the caption for its own placement. The main project retains its full wording. Both remain linked to P1's overview.

| Action | Expected result |
|---|---|
| Edit shared wording | All uses inheriting that wording update. A deliberate placement-specific caption remains |
| Edit just the highlight | Only the highlight receives a local caption |
| Reset the highlight caption | It inherits the shared resume wording, or the accepted master text when the shared replacement is absent |
| Hide the shared field | All placements omit it. No caption can bypass that decision |
| Hide just the main placement | Highlight stays visible if otherwise eligible |
| Remove the highlight from layout | Preserve its configuration for review or restoration until deliberately discarded |
| Move a block to another page | Same field and placement. Only its temporary layout fragments change |

A shared AI lock protects every placement of a field. A placement lock also prevents a change upstream from silently altering that locked appearance through automated editing. The owner may deliberately edit protected wording after seeing its affected placements.

## 4. Saved design

### 4.1 The authoritative tree

Store the active design in `draft_design_versions`. The root and ordered child lists determine section, column, block, bullet and link order. A placement lookup is a derived index. Field bindings, local wording, selection status, matching preferences and AI locks are kept in their respective resume records.

**Worked design F1.** This is a complete small tree for the platform application. The component name includes its pinned version. Omitted settings use that component version's declared defaults. The page region in this example reserves combined header and footer space of 12 mm. Section titles are catalog label keys. Names, descriptions and link values are resolved separately.

```json
{
  "schema": 1,
  "resume": "F1",
  "designVersion": 12,
  "template": "classic@3",
  "theme": "platform@2",
  "page": {
    "size": "A4",
    "marginsMm": [15, 15, 15, 15],
    "headerReserveMm": 6,
    "footerReserveMm": 6
  },
  "root": "doc",
  "nodes": {
    "doc": { "type": "Document@1", "children": ["scope"] },
    "scope": { "type": "ThemeProvider@1", "children": ["page"] },
    "page": { "type": "PageLayout@1", "children": ["body"] },
    "body": { "type": "Stack@1", "children": ["intro", "work", "projects", "certs"] },
    "intro": {
      "type": "ProfileHeader@1", "item": "about-F1",
      "placement": "about-main", "children": ["summary"]
    },
    "summary": {
      "type": "SummaryBlock@1", "item": "about-F1",
      "placement": "summary-main", "field": "summary"
    },
    "work": { "type": "Section@1", "label": "experience", "children": ["role"] },
    "role": {
      "type": "ExperienceBlock@2", "item": "role-F1",
      "placement": "role-main", "children": ["a1", "a3"]
    },
    "a1": { "type": "Achievement@1", "item": "A1-F1", "placement": "a1-main" },
    "a3": { "type": "Achievement@1", "item": "A3-F1", "placement": "a3-main" },
    "projects": { "type": "Section@1", "label": "projects", "children": ["p-main"] },
    "p-main": {
      "type": "ProjectBlock@2", "variant": "compact",
      "item": "project-F1", "placement": "project-main",
      "tokens": { "heading.color": "#165A54" },
      "children": ["demo", "repo"]
    },
    "demo": { "type": "Link@1", "slot": "links", "linkKey": "demo" },
    "repo": { "type": "Link@1", "slot": "links", "linkKey": "repository" },
    "certs": { "type": "Section@1", "label": "certificates", "children": ["c-main"] },
    "c-main": {
      "type": "CertificateBlock@1", "variant": "standard",
      "item": "cert-F1", "placement": "cert-main"
    }
  },
  "unplaced": []
}
```

The tree has 16 nodes and seven explicit placements. The two Link nodes inherit the enclosing project placement and use approved link slots on that project. The ProfileHeader renders identity and contact only. Its SummaryBlock child owns the summary, so it is emitted exactly once. The two achievement nodes appear under the employment block. Neither contributes to the project overview.

### 4.2 Tree validation

Validate on import, design edits, migration, restore and freeze. Private drafts can retain recoverable problems. Reject structurally invalid writes and report the specific path.

| Check | Rule and failure example |
|---|---|
| Root and reachability | Exactly one active Document root. Every other stored node must be reachable from that root or a listed unplaced root, never both |
| Cycles and ownership | Traverse with active and completed sets. Reject an edge to an ancestor or a node with two parents. Repeated content uses separate nodes |
| Structural grammar | PageLayout owns page regions. Columns owns ordered Column or Sidebar children. A Section accepts compatible blocks. A primitive cannot contain a section |
| Slot compatibility | Resolve the component version, item kind, slot name and cardinality. Infer a slot only when exactly one is legal |
| Source identity | Verify item ownership and matching field keys. An education summary cannot bind to profile summary just because both are text |
| Unique placements | Reject duplicated placement IDs within a draft. Reject duplicated link keys under one placement unless a stable repeated child identity distinguishes them |
| Styles and assets | Validate token types, permitted units, available font faces and approved assets. Reject arbitrary CSS, executable markup and unresolved references |
| Bounded work | Enforce configurable depth, expanded node, text, asset and page budgets. On limit, return an actionable error without trimming content |

An unplaced root is a preserved subtree outside the active layout. The owner must place it or explicitly omit it before distribution if it contains selected content. An intentionally hidden item already has an owner decision. It should not generate a recurring unplaced warning.

### 4.3 Save, reopen and fork

A layout change creates a new immutable design version. In one transaction validate the expected draft version, save the candidate design, replace its derived placement lookup and advance the active pointers. A wording-only edit advances the draft version and reuses the design. Recompute affected layout measurements in both cases.

Reopen the exact saved design on any device. Fork by allocating new draft-local IDs and translating every node, placement, caption, hidden choice and lock through one mapping. Preserve source identities, accepted versions and pinned catalog references. Do not copy share links, analytics, model requests or unresolved suggestion jobs.

Restoring a revision creates a new private draft. Recheck source availability and current access. Preserve the original recipient package. If the design was authored with a retired component, present the migration described in section 13.

## 5. Wording

### 5.1 Field contract

Two content kinds are sufficient. A bound field resolves one stored master value. A resume-only field contains original text deliberately authored for this draft. The editor labels the difference. Empty master data never authorizes the engine to assemble a substitute from employment history.

The following records illustrate the private binding state. A scoped edit is separate from the field's identity. The lock and visibility flags survive changes to presentation.

```json
[
  {
    "resume": "F1", "item": "about-F1", "field": "summary",
    "source": { "recordId": "profile-Mira", "field": "summary", "version": 4 },
    "replacement": "Backend engineer focused on deployment tooling",
    "hidden": false, "locked": true
  },
  {
    "resume": "F2", "item": "about-F2", "field": "summary",
    "source": { "recordId": "profile-Mira", "field": "summary", "version": 4 },
    "replacement": "Backend engineer with experience mentoring developers",
    "hidden": false, "locked": false
  },
  {
    "resume": "F1", "item": "project-F1", "field": "overview",
    "source": { "recordId": "P1", "field": "overview", "version": 3 },
    "replacement": "Built a dashboard to track deployment status",
    "hidden": false, "locked": true
  },
  {
    "resume": "F1", "item": "cert-F1", "field": "description",
    "source": { "recordId": "C1", "field": "description", "version": 2 },
    "replacement": "Coursework in cloud monitoring",
    "hidden": true, "locked": false
  },
  {
    "resume": "F1", "item": "A1-F1", "field": "text",
    "source": { "recordId": "A1", "field": "text", "version": 1 },
    "hidden": false, "locked": false
  }
]
```

The server derives the source from the item and field. A client can provide an expected version to detect a stale edit. Reject a supplied change to the source identity. A missing replacement means inherit. Use an explicit visibility setting to omit a field, so an accidental empty string cannot erase the prior wording.

### 5.2 Summary lifecycle

Mira's master summary v4 reads "Backend engineer who builds deployment tools and mentors developers." The wording in each fork above draws only on that field. A job description can suggest emphasis. A tag, credential or unrelated achievement cannot supply additional facts for the rewrite.

| Step | Platform resume F1 | Team lead resume F2 | Master and history |
|---|---|---|---|
| Save both replacements | Deployment tooling wording, locked | Mentoring wording | Master v4 remains intact |
| Save F1 as a named wording option | Independent local copy retained | May apply the option to its own summary after review | Option points to profile summary v4 |
| Create F3 from F1 | F1 unchanged | F2 unchanged | F3 points to profile summary v4 directly. It never depends on F1 |
| Correct A1 from 28% to 26% | Review the included A1 bullet only | A1 absent, no A1 prompt | No summary reference changes |
| Save a revised master summary v5 | Retain existing text with review prompt | Retain existing text with review prompt | Existing v4 options require comparison before reuse |
| Adopt v5 and reset in F1 | Show v5 wording. Preserve the lock unless explicitly changed | F2 can still be pending | Published R1 remains frozen |
| Review F2 independently | No effect | If accurate, retain local wording and acknowledge v5. Otherwise rewrite or adopt v5 | No implicit master write |

If Mira has never entered a summary, offer **Add master summary** and **Write for this resume only**. The latter creates an unbound local item. If she later creates a master summary, show both texts before she deliberately links them. A missing or restricted binding cannot be silently converted into local text.

### 5.3 Field resolution and correction rules

1. Check purpose, permissions, item eligibility and binding validity. A missing required binding is a problem for the owner. Never resolve it to the latest record automatically.
2. Respect ancestor, item, shared-field and placement visibility. A narrower style or caption cannot override a hidden ancestor.
3. For a visible, eligible field, choose the placement-specific caption if explicitly configured, then the shared resume replacement, then the accepted master value. For original local text use its own approved value.
4. Enforce field class. Format a date from its structured value, including precision. Select actual contact destinations. Format a metric without changing its value or unit. Official titles and issuers remain factual.
5. Keep source and edit provenance only in authorized views. Return an opaque output handle to the rendering stage.

A master update can change a sibling field on the same record. Compare the accepted and current values of the bound field before warning. An unchanged project overview does not require rewriting because a demo URL changed. Revalidate the URL separately. A permission or visibility change takes effect on new reads even if wording is unchanged.

A material source change invalidates stale suggestions and requires owner review before new distribution. If a credential has expired, make its status clear and never infer currency from the absence of an end date. If the owner independently wrote the same number in local text elsewhere, there is no automatic dependency. An optional search can help find repetitions.

### 5.4 Saved options and AI proposals

A saved wording option has one owner, source record, field key, source version, name, text and option version. Applying it copies text into a permitted target with exactly the same record and field. A matching field type alone is insufficient. Updating an option never edits prior copies.

An AI proposal refers to a single target with expected draft, binding, policy, grant and effective preference versions. Proposals never enter the recipient output until accepted. At acceptance check that the field remains unlocked, its source is eligible and the initiating authorization is still valid. The owner can reject a proposal without changing the last saved text. If an accepted edit is later undone, restore its previous local state rather than blindly resetting to the master.

**Boundary case.** A bulk "shorten this resume" request can return separate proposals for summary, P1 overview, C1 description and individual achievements. Skip locked or disallowed fields. Show independent decisions. Never fold A1 into P1 or derive the master summary from a list of bullets.

## 6. Themes

### 6.1 A reusable theme and a reusable component

A **theme** is a versioned collection of named style values. A **ThemeProvider** is the component that applies those values to a document or subtree. The provider has no content of its own. It introduces no heading, frame or gap unless an explicit layout component supplies one.

| Token family | Example | Validation and effect |
|---|---|---|
| Palette | accent, surface, text, muted, rule | Resolve to concrete colors against the actual surface. Use opaque colors for ordinary print text |
| Typography | body.font, heading.font, body.size, lineHeight, weight | Pick a permitted font asset and real face. Font or weight changes trigger line measurement |
| Spacing | gap.item, gap.section, inset.block | Nonnegative typed lengths. Adjacent empty groups cannot retain an orphan gap |
| Decoration | rule.width, border.radius, bullet.marker, icon.size | Keep decorative marks separate from text. Reserve their measured width |
| Link | link.color, link.decoration | Preserve a visible cue beyond color and a meaningful label |
| Page | margin.top, margin.bottom, footer.reserve | Root-only geometry. Nested providers cannot change paper dimensions or reset page numbering |
| Component defaults | ExperienceBlock title style, CertificateBlock issuer color | Restrict to catalog-declared presentation properties. No access to record selection or content |

**Example theme package.** Values below are illustrative. The asset catalog supplies exact font files and fallbacks. A token reference is evaluated after choosing the winning declaration in its scope.

```json
{
  "id": "platform@2",
  "extends": "editorial@1",
  "tokens": {
    "accent": "#244A82",
    "surface": "#FFFFFF",
    "body.color": "#202B38",
    "body.font": "inter-regular@1",
    "body.size": { "value": 10.5, "unit": "pt" },
    "body.lineHeight": 1.35,
    "heading.font": "inter-semibold@1",
    "heading.color": { "ref": "accent" },
    "link.color": { "ref": "accent" },
    "link.decoration": "underline",
    "rule.color": { "ref": "accent" },
    "gap.item": { "value": 2, "unit": "mm" },
    "gap.section": { "value": 4, "unit": "mm" }
  }
}
```

### 6.2 Resolve tokens predictably

At the root, start with system defaults, apply the saved base chain from oldest to newest, apply the selected theme, then resume adjustments. For each nested provider inherit the parent's declarations and overlay only its declared changes. Component defaults can supply missing role values. Explicit local block adjustments win for that block and its inheriting descendants. No sibling should inherit a local adjustment.

When a nested provider references a saved preset, apply only its explicitly declared overlay unless the owner selected **Replace subtree theme**. Preview replacement as a distinct action. The root page size, margins and header reservations remain root-owned. In the saved design, explicit page settings override theme page defaults once.

1. Resolve the theme version chain. Reject a missing parent, incompatible version or cycle before drawing.
2. Build the winning declaration for each token in the current scope. Keep its origin so the property editor can explain the value.
3. Resolve references against the winning declarations. Detect a cycle such as accent referring to heading.color while heading.color refers back to accent. Report the full path to the owner.
4. Check units, required token types and font availability. Apply a documented system default only for an optional omitted token. An invalid explicit value needs repair.
5. Recalculate only the affected subtree. A color-only change usually leaves pagination intact. A typeface, spacing, border width or icon size change requires new measurements.

### 6.3 Color example and owner controls

In the section 4 tree the project heading explicitly uses dark green. The theme supplies navy blue through the accent token. Mira changes the resume accent to purple.

| Element | Original | After resume accent becomes #613B85 | After resetting only the project heading |
|---|---|---|---|
| Experience heading | #244A82 | #613B85 | #613B85 |
| Project heading | #165A54 | #165A54 | #613B85 |
| Project demo link | #244A82 | #613B85 | #613B85 |
| Another fork using the saved theme | #244A82 | #244A82 | #244A82 |

**Reset to inherited** removes one local declaration. It does not copy today's inherited color into the local block. A later accent change must still flow through. The editor should show the current color, its source and the value that reset would reveal.

Provide distinct commands for **Apply to this resume**, **Save as new theme** and **Save new theme version**. A company name is an organizational label for the owner. It cannot load untrusted styles, infer a logo, leak a job target into output or change another application. Workspace dark mode is independent.

### 6.4 Readability and fonts

For web previews, use WCAG 2.2 contrast checks of 4.5 to 1 for ordinary text and 3 to 1 for qualifying large text. Also examine link cues, visible focus, semantic order and control names. Use the same contrast targets as print design checks, with a separate grayscale review. Against white, the example body color is approximately 14.34 to 1, navy 8.84 to 1, green 8.00 to 1 and purple 8.49 to 1. Recalculate after any surface or opacity change. A color calculation alone cannot establish document accessibility. See reference 1.

Record font asset ID, face, weight, language coverage and permission to embed. Test names and paragraphs in Latin, Devanagari, Telugu and mixed-script text as part of the fixture set. Select a compatible fallback for a shaped text run, measure again and show the effect on line breaks. If no supported face covers the text, report the affected field. Never silently replace missing characters with boxes or strip them.

## 7. Templates

### 7.1 Portable structure

A saved template describes the layout, component versions, slot purposes, variants, default theme, token adjustments and page behavior. It uses roles such as "main projects" to request selected items of a compatible kind. It cannot fetch arbitrary profile fields or select all master records.

The following is a portable template recipe. It compiles into concrete nodes with fresh IDs when applied. The `selected` keyword refers to the candidate's approved selection. The navigation order follows the ordered regions.

```json
{
  "template": "lead-sidebar@1",
  "schema": 1,
  "theme": "charcoal@1",
  "page": { "size": "A4", "breakPolicy": "content-aware" },
  "header": [
    { "purpose": "identity", "component": "ProfileHeader@1" },
    { "purpose": "summary", "component": "SummaryBlock@1" }
  ],
  "layout": {
    "component": "Columns@1",
    "gapMm": 6,
    "regions": [
      {
        "role": "main", "weight": 2,
        "slots": [
          { "purpose": "employment", "selected": "experience", "component": "ExperienceBlock@2" },
          { "purpose": "projects", "selected": "project", "component": "ProjectBlock@2", "variant": "compact" }
        ]
      },
      {
        "role": "sidebar", "weight": 1,
        "slots": [
          { "purpose": "credentials", "selected": "certificate", "component": "CertificateBlock@1" },
          { "purpose": "skills", "selected": "skillGroup", "component": "SkillGroup@1" }
        ]
      }
    ]
  }
}
```

Each repeat slot expands into an appropriate section and its records. Bring across their compatible selected child fields, bullets and links in the existing order. The identity and summary slots bind the same profile item through distinct components. Compile them into one ProfileHeader with one SummaryBlock child. An empty sidebar collapses under the configured rule, and the main column then gets a fresh full-width measurement.

### 7.2 Safe template export

Construct a new recipe from an allowlist of structural properties. Never serialize a draft and rely on deleting a handful of known personal fields. Preserve generic section label keys, layout weights, eligible theme references and compatible break policies. Replace custom personal headings with empty labeled slots unless the owner explicitly supplies a reusable generic label after review.

Exclude resume IDs, item IDs, source versions, personal text, images of the owner, saved wording, lock state, hidden content, internal job labels, tag names, AI excerpts, actual link targets, share secrets, tracking IDs and asset metadata that identifies the user. A font or icon reference must be an approved reusable asset. A missing license or unavailable design dependency requires a substitute or a repair.

**Transfer check.** Export Mira's template and apply it to a student who selected only identity, degree and project. The student sees no Mira, Northwind, tracking token, hidden C1 description or empty employment heading. This particular sidebar recipe has no education slot. The degree must appear under **Needs placement**. Offer a new Education section in the main column. The student must be able to place it before exporting.

### 7.3 Applying a design without losing work

| Stage | Engine action | What the owner sees |
|---|---|---|
| Inspect | Validate pinned versions, layout grammar and token dependencies | Any incompatible components or fonts |
| Match | Match purpose, item kind and compatible fields. Reuse a placement only when its purpose and bound item agree | Old and proposed location for each section |
| Preserve | Transfer surviving placement references, local style choices, field locks and hidden choices | Summary of carried-over changes |
| Review | List unmatched selected items, conflicting variants, extra captions and any affected lock | Place, explicitly omit or cancel |
| Preview | Resolve with the current theme first. Separately offer the template's suggested theme | Page count, changed styles, missing fonts and active warnings |
| Commit | Recheck draft and design versions, then save all changes atomically | A single undoable template change |

Never use fuzzy title matching to decide that two unrelated fields are equivalent. If two placements of the same project become one, present both caption choices to the owner. Keep the other placement recoverable. A draft-only client cannot remove a locked field by hiding its parent, changing a template or choosing a variant that drops it.

The engine's `TemplateExporter.Export` constructs the portable recipe from a validated design and explicitly reusable dependencies. `TemplateCompiler.Compile` previews that recipe against a destination draft. It takes selected records from the existing active and unplaced tree, matches by record kind and section purpose, and preserves the destination's placement and link identities. A missing section produces a review entry with a suggested compatible slot. Multiple placements remain separately recoverable. The compiler returns a candidate for owner review and the caller's version-checked save.

### 7.4 F1 and F2 after a switch

F1's working tree appears in section 4. F2 uses the same registry with different selections. Before applying the sidebar template, F2 has A2 and a locally reworded A3, a team-oriented P1 summary and C1's access-management description. A1 is absent. The following is the expected active structure after the owner selects the sidebar and its charcoal theme.

| Ordered path in F2 | Content and binding | Preservation check |
|---|---|---|
| Header / identity / summary | Profile summary v4, mentoring wording | Independent of F1's locked summary |
| Main / experience / role | A2 then A3, each with its own text source | No new A1 and no automatic A3 rewrite |
| Main / projects / compact P1 | P1 overview v3, "Built a dashboard that gave two teams a shared view of deployments" | F2's hidden demo label stays hidden. Suppress the whole link if it lacks an approved accessible label |
| Sidebar / credentials / C1 | C1 description v2, "Coursework in access management" | Hiding and showing returns that wording. Official issuer remains Northwind Academy |
| Sidebar / skills | Only explicitly selected skills | Collapse when empty. Do not promote matching tags |

Moving C1 into a narrow sidebar changes wrapping. If the credential cannot fit legally, show its specific placement and offer to move it to the main column. A compact variant cannot shorten or omit the credential without an explicit content edit.

## 8. Editing

### 8.1 Interaction model

On a wide screen show the ordered component tree, current preview and selected properties together. On a narrow screen switch between **Content**, **Preview** and **Design** while retaining selection, focus and scroll position. Tapping a word in a split PDF preview should return the owner to the underlying field. A fragment is never an editable duplicate.

| Gesture or control | Typed action | Recalculation |
|---|---|---|
| Drag a section or choose Move up | Move an existing node under an allowed parent | Recompute order and affected pages |
| Change experience layout | Select a supported variant | Expand that block again and remeasure |
| Rewrite the current summary | Set a replacement on its binding | Resolve one field and downstream flow |
| Select Hide description | Set field visibility | Collapse empty groups and adjust separators |
| Set project heading color | Write a local token declaration | Update paint and contrast checks |
| Set a new body font | Set a resume token or pin a new theme | Remeasure every inheriting run |
| Choose another template | Apply a reviewed mapping plan | Rebuild the design and all pages |
| Select Reset wording | Clear one scope's replacement | Restore the next eligible value and refresh its preview |

**Distinguish reset actions.** "Reset wording" restores text. "Reset style" removes a local token. "Use latest profile value" changes an accepted source version after review. "Remove from layout" preserves the item for recovery. Avoid an ambiguous global Reset on a record.

### 8.2 Commands and recovery

Each command supplies a target resume, expected draft version, stable target and typed parameters. Structural operations also include the expected design version. The service derives the actor, checks permissions, simulates the complete change and validates the resulting tree. One denied write cancels the whole batch. Independent generation requests may report skipped locked fields.

Store the information needed to reverse a command, including the former parent and child position for moves. Undo and redo are new authorized changes. They cannot restore denied data or roll back an unrelated owner's later save. Changing an approved suggestion requires the same checks as changing any saved wording.

On a version mismatch keep local input in the active editor. Show the current saved version and explain which field changed. Let the owner reload deliberately or preserve the local state as a separate private draft after rechecking permissions. Retrying a network request reuses its operation key. Reordering a list cannot create another record.

### 8.3 Owner, assistant and recipient views

| Data | Owner editor | Authorized draft-only assistant | Recipient and PDF worker |
|---|---|---|---|
| Selected public wording | Preview and edit | Permitted fields only | Resolved visible text |
| Selected manual-only field | Preserve for the owner | Exclude text, snippets and saved variants | Include only if separately authorized for distribution and visible |
| Hidden wording and previous versions | Inspect and restore when allowed | Omit restricted or hidden material | Omit completely |
| Private notes and evidence files | Separate private profile tools | Never provided | Never provided |
| Matching preferences and job context | Review and configure | Eligible constraints for the granted task | Omit |
| Source IDs, bindings and locks | Internal inspector | Only permitted handles and lock status | No private identifiers or history |
| Tracking plan | Inspect approved destinations and choices | No delivery authority by default | Distribution-specific links where permitted |

The assistant can arrange eligible unlocked items and request independent rewrites. It cannot accept a suggestion, edit final wording directly, alter saved preferences, unlock text or publish under a draft-only grant. A private editor URL returned to a client requires owner authentication. An owner preview is never an input to the assistant.

**Fork preference example.** Under one application, pin P1 in the technical fork and exclude it in a leadership fork. Both can retain previously saved text. A new search follows each fork's current preferences. Exclusion from matching does not quietly erase a selected block. Marking P1 manual-only withholds its text from both AI requests. Neither a pin nor an old cache can grant access.

## 9. Resolution

### 9.1 Inputs, order and reproducibility

A resolution request names a purpose, content version, design version, template and theme versions, catalog build, selected assets, locale and display date. Use the versioned values from one consistent read. Pass only the fields allowed for the purpose. Fetching the latest theme, date or profile value inside a component would make a saved document unstable.

The proposed procedure below describes control flow. It does not require a particular programming language.

```text
resolve(request)
  verify actor, purpose and current authorization
  load an authorized snapshot at the requested versions
  validate structure, supported components and field kinds
  resolve ordered nodes and applicable theme scopes
  for each eligible placement in reading order
    check visibility and permission before producing any text
    resolve each selected field independently
    expand the component using typed values and effective styles
    remove empty optional groups and their separators
    append visible semantic elements and permitted diagnostics
  check pending reviews, unplaced items and broken dependencies
  return only the result allowed for the requested purpose
```

Generate the published view through a fresh recipient allowlist. Avoid passing a rich editor object to the browser and visually hiding private content. Owner diagnostics can refer to source IDs. Use unrelated, opaque handles for output fragments. Keep any reverse mapping needed for the editor in a separate private structure.

The saved-draft preview reads the active design and current field policy under the owner lock. `DocumentResolver` validates the existing structure, then builds fresh projections for each purpose. An earlier selection can remain in the design after its visibility changes, so the layout can reopen while the projection omits that value. The recipient endpoint returns the semantic elements and logical destination inventory. Source bindings, lock state, and repair details stay with the owner preview.

### 9.2 A resolved project

The following shows a fragment of the recipient-safe semantic model before distribution URLs are assigned. Link destinations are in an approved delivery inventory. The two link tokens identify slots with distinct purposes. Each of the four strings has its own backing value.

```json
{
  "role": "article",
  "children": [
    { "role": "heading", "level": 3, "text": "Deployment dashboard" },
    { "role": "paragraph", "text": "Built a dashboard to track deployment status" },
    {
      "role": "group",
      "children": [
        { "role": "link", "text": "View dashboard demo", "slot": "out-7" },
        { "role": "link", "text": "Repository", "slot": "out-8" }
      ]
    }
  ]
}
```

"Deployment dashboard" and the link labels are illustrative selected values. The example contains no source references, job description, hidden certificate text or internal share labels. A recipient should receive only links included in the reviewed inventory.

### 9.3 Diagnostics

| Code | Effect | Owner action |
|---|---|---|
| SOURCE_KEY_MISMATCH | Reject mutation | Choose the matching source field |
| SOURCE_CHANGED | Review before distributing changed facts | Compare the accepted source and new source |
| SLOT_UNPLACED | Block distribution of an unresolved selection | Place the item or confirm omission |
| TEMPLATE_CYCLE | Reject invalid design | Remove the recursive node or theme reference |
| LOCKED_TARGET | Deny delegated edit | Owner can review the field independently |
| FONT_SUBSTITUTION | Require confirmation if presentation changes | Inspect fallback and updated page count |
| TEXT_UNRENDERABLE | Block affected output | Select a font with the necessary glyphs |
| CONTRAST_LOW | Readability warning | Choose an accessible token combination |
| PAGE_GOAL_EXCEEDED | Advisory while all content still fits complete pages | Keep extra pages or review suggested changes |
| NO_LEGAL_BREAK | Block clipped distribution | Move, resize or change the problematic component |
| OUTPUT_MISMATCH | Withhold generated artifact | Recompute from approved inputs and inspect the first divergent element |

A private draft can save incomplete content. A structurally malformed tree or unauthorized command is rejected before saving. A print-only overflow blocks printing. A product requirement that applies to all distribution, such as unresolved selected content or an unreviewed factual correction, also blocks web publication.

## 10. Rendering

### 10.1 One semantic document, multiple presentations

The semantic document preserves headings, paragraphs, lists, contact methods, ordered records and logical links. Render ordinary text as selectable text. Declare the document language and identify language or direction changes where known. Decorative icons add no duplicate spoken labels. A date such as "2023" stays a year when no month is recorded.

| View | Layout behavior | Agreement required |
|---|---|---|
| Owner editing canvas | Immediate updates and selectable fields, with private controls | Uses current local state and clearly marks unsaved changes |
| Recipient web page | Responsive sections, reflow at narrow widths, supported font fallbacks | Same selected text, heading sequence, visible links and theme choices |
| Print preview | Actual paper dimensions, fixed page reserves and measured breakpoints | Same authorized package, fonts and print plan as the PDF |
| Hosted PDF | Viewer loads the stored artifact under access checks | Same file bytes as the approved artifact for this distribution |
| Downloaded PDF | Fixed pages with text and native links | Same approved visible facts and distribution-specific destinations |

A private editing canvas may briefly show pending changes while a server check is running. Label that preview as provisional. An approved print preview must carry the input versions of the print plan. If a font, theme, visibility decision, application wording or paper size changes, invalidate that approval and request a fresh plan.

### 10.2 Reading order and responsive columns

The tree is the semantic authority. Order the main column and sidebar explicitly. In a narrow view stack those regions in that order. A visual rearrangement that needs a different reading order must update the tree. Reversing columns only through styling can leave keyboard navigation and text extraction inconsistent.

For a multicolumn page region, choose an explicit policy.

- **Sequential columns** consume one logical stream down column one, then column two, then the next page. Split at eligible content boundaries. A decorative vertical rule never enters the text stream.
- **Independent main and sidebar regions** each have an ordered stream. Preserve the region order in the semantic document. For print, allow a side-by-side region only where the physical fragment order can preserve that sequence. A region spanning pages may need to be divided into successive ordered bands or stacked after owner review.
- **Safe fallback** offers a reviewed single-column print variant when the reading sequence cannot be preserved. Show the new page count and any style changes. Never silently rearrange content to pass a check.

For example, the main region contains a long role followed by P1 and the sidebar contains C1. If P1 moves to page two while C1 would appear on page one, a page-by-page reader could encounter C1 before P1. Keep the sidebar with a following complete band, or propose stacking the regions in main-then-sidebar order. Inspect both PDF structure and extracted text. Do not promise a particular third-party screening result.

### 10.3 Measurement inputs

Pin the renderer build, font assets, locale, page units, theme version, image dimensions and output mode. Measure with print styling at the actual available width. Wait for loaded fonts and decoded images. A hidden measurement container must participate in layout. Do not estimate lines by character count.

Key reusable measurement results by resolved content version, relevant style and font versions, width, locale, writing direction and renderer build within the authorized scope. Changing a word can invalidate every later page break. Reuse a previous page boundary only when both the incoming content position and the measured conditions match.

A long destination may use a shorter approved label while keeping the approved URL intact. If the URL itself is displayed, provide safe wrapping opportunities. Never insert visible hyphens into a copied address. Selectable text, directionality, annotations and line grouping all require checks in the generated file.

## 11. Pagination

### 11.1 Page geometry and units

Use physical units for paper, margins and reserved areas. Preserve fractional values through measurement. Convert consistently when the print layout reports CSS pixels. The CSS relationship is 96 CSS pixels to one inch, 25.4 mm to one inch and 72 points to one inch. See references 2 and 3.

For the worked design, all four margins are 15 mm. The running header and footer each reserve another 6 mm inside the margins. Gaps belonging to these repeating elements are included in their reserves. Apply margins exactly once.

| Measurement | A4 | US Letter |
|---|---:|---:|
| Paper width x height | 210 x 297 mm | 215.9 x 279.4 mm |
| Usable width after side margins | 180 mm | 185.9 mm |
| Height after vertical margins | 267 mm | 249.4 mm |
| Usable body height after both reserves | 255 mm | 237.4 mm |
| Body height in CSS pixels, rounded for display | 963.78 | 897.26 |
| Main width with 2 to 1 weights and 6 mm gap | 116 mm | 119.93 mm |
| Sidebar width with the same gap | 58 mm | 59.97 mm |

For columns, subtract the gap before dividing the remaining width by the sum of the weights. Apply each column's own padding before measuring text. A full-width identity band placed above the columns consumes height once on that page. Repeating page decorations occupy only the space reserved for them.

### 11.2 Legal breaks and progress

Components publish eligible break positions with the smallest amount of meaningful content that must follow their heading. Honor explicit new-page instructions at valid boundaries. Otherwise keep a compact block together when it fits on an empty page. CSS break hints supplement the engine's measured plan. Reference 4 describes the relevant fragmentation mechanisms.

| Element | First choice | If it does not fit a fresh page |
|---|---|---|
| Profile header | Keep name and first visible contact or headline together | Wrap contact items on logical boundaries, then move optional rows |
| Section heading | Keep with the first visible entry or its minimum start | Report an oversized heading if no meaningful start can follow |
| Experience | Keep heading, employer, dates and the start of the first selected bullet | Break between bullets, then within a long paragraph at legal line boundaries |
| Project | Keep title with first descriptive content | Split contributions, then long text. Move a short link group together |
| Certificate or degree | Keep short records together | Wrap long names and split optional descriptive paragraphs while preserving identity |
| Paragraph or long bullet | Prefer a whole block or a complete group of lines | Prefer at least two lines on each side when feasible. Expose any relaxed rule |
| Image or other indivisible item | Place whole within its allowed box | Offer proportional resize within declared limits or a different layout. Otherwise report NO_LEGAL_BREAK |

**Progress rule.** A successful layout step consumes content, moves once from an occupied region to a new empty one or returns a diagnostic. Never keep opening blank pages for the same unplaceable item. Close a page only when it contains meaningful content. A trailing spacer or explicit break must not create a final blank page.

```text
for each ordered flow region
  measure content for the region width
  while content remains
    reserve the current header and footer exactly once
    find the next block and its minimum meaningful start
    if the complete block fits
      place it and advance
    else if the block fits a fresh region and the current region has content
      open the next allowed region and retry
    else if an eligible nonempty prefix fits the current region
      place the longest acceptable prefix and continue with the remaining content
    else if the current region has content
      open the next allowed region and retry
    else
      report NO_LEGAL_BREAK with the responsible block and dimensions
      stop this plan
remove regions containing only decoration
verify fragment sequence, page bounds and complete content coverage
```

When width differs in the next region, remeasure the remaining content there. Record fragments with a source element handle and a nonoverlapping content range. For shaped text, use valid grapheme and line boundaries. Do not split a character sequence or create a second bullet marker for a continuation. Repeated continuation labels and page numbers are presentation elements and must not duplicate factual text in the extracted reading sequence.

### 11.3 Worked A4 and Letter fixture

The next fixture isolates the choice of paper size. Its block heights are synthetic, include leading gaps and deliberately stay constant across widths. In a real export, measure both widths independently. All five groups are short enough to stay together on a fresh page.

```json
{
  "fixture": "paper-size-boundary",
  "marginsMm": [15, 15, 15, 15],
  "reservesMm": [6, 6],
  "groups": [
    { "id": "identity", "heightMm": 28 },
    { "id": "summary", "heightMm": 22 },
    { "id": "experience", "heightMm": 109 },
    { "id": "projects", "heightMm": 57 },
    { "id": "certificates", "heightMm": 32 }
  ],
  "expected": {
    "A4": [["identity", "summary", "experience", "projects", "certificates"]],
    "Letter": [["identity", "summary", "experience", "projects"], ["certificates"]]
  }
}
```

| After placing | Cumulative height | A4 space left | Letter space left on page one |
|---|---:|---:|---:|
| Identity | 28 mm | 227 mm | 209.4 mm |
| Summary | 50 mm | 205 mm | 187.4 mm |
| Experience | 159 mm | 96 mm | 78.4 mm |
| Projects | 216 mm | 39 mm | 21.4 mm |
| Certificates | 248 mm | 7 mm | Moved to page two |

The 32 mm certificate group is 10.6 mm taller than the remaining Letter space. Keep its heading and entry together. A one-page preference can show "Reduce the layout by at least 10.6 mm in this preview" and offer a compact experience variant, smaller approved spacing or an owner-selected omission. Only a new measurement can confirm that an option works. The owner can always keep both pages.

### 11.4 Oversized content fixture

Consider a fresh 255 mm A4 body. A 15 mm role heading precedes three bullets measuring 90, 102 and 120 mm, with gaps included. Place the heading and first two bullets on page one, using 207 mm. The third bullet fits on a fresh page and moves intact. With an optional 8 mm continuation label, page two uses 128 mm. The three bullet texts remain independent and appear once each.

For a single bullet of 70 lines at 5 mm each, the same heading leaves room for 48 lines. A legal split after line 48 leaves 22 lines. An 8 mm continuation label plus those lines uses 118 mm on page two. If an indivisible item is 260 mm tall with no supported resize, stop at the first empty 255 mm body and report the 5 mm excess. No extra blank sheets are useful.

### 11.5 Stability and print settings

Use one source for page geometry. A recommended implementation builds explicit page boxes with body insets and sets the CSS page margin to zero. The worker uses the CSS page size, a scale of one and no second header or footer from the browser. Enable print backgrounds when the approved design depends on them. See reference 5.

Use stable space for page numbers, including transitions such as page 9 to page 10. If a footer changes size after the total page count is known, recompute and compare the ordered break positions. Stop if a prior plan recurs without convergence or a configured pass limit is reached. Return a diagnostic for review. Never ship a truncated fallback.

The worker compares the resulting file against the planned page count, paper dimensions, selected text and annotations. Verify actual margins, page edges and fragment order using the generated output. A browser's automatic break can diverge from a measured plan. If it does, retain the failed job privately for permitted diagnostics and withhold the affected artifact.

## 12. Distribution

### 12.1 Freeze before sharing

| Bundle | Contents | Restrictions |
|---|---|---|
| Private restoration | Exact draft design, accepted bindings, local edits, placement settings, unplaced items, locks, matching choices, dependencies and owner review state | Never ship to recipients or render workers |
| Recipient document | Approved semantic elements, concrete style values, allowed assets, approved layout and logical link slots | No hidden content, source metadata, preference history or tracking secrets |
| Delivery plan | Revision, channel, final destinations, individual tracking choices, approved link references and access settings | Bound to one distribution. Reusing a saved file preserves its identity |

Before issuing a revision, recheck material source changes and current authorization against the exact draft and design versions. A slow impact report cannot substitute for the final check. A failed export job cannot produce a public link. Later changes to a component, theme, profile or AI suggestion leave the saved revision untouched.

### 12.2 Logical links and delivered links

Each approved link slot has a stable identity within its placement. The delivery service assigns the occurrence ID for a tracked distribution. A wrapped URL can produce several clickable rectangles on a page. All rectangles for the same logical link resolve to the same occurrence. A repeated link in a different placement receives a different occurrence even if it has the same destination.

| Distribution | Engine placement and slot | Delivery behavior |
|---|---|---|
| E1 tracked PDF | project-main / demo | Opaque link L1 |
| E1 tracked PDF | project-main / repository | Opaque link L2 |
| E1 tracked PDF | project-highlight / demo | Opaque link L3 for the second placement in this example |
| E2 new tracked PDF | project-main / demo | New occurrence in E2, independent from E1 |
| Clean PDF | Each visible slot | Direct approved destination. No tracking request |
| Either mode | Email and telephone | Direct approved action |

The IDs above are local to this example. Group click history by distribution and occurrence. A first click on Demo, first click on Repository and another click on Demo must classify as first, first and repeat. A replay of the same event adds nothing. Never group the two project links by their containing component.

A rendered preview has no recipient activity. Hosted viewer visibility, byte requests, deliberate downloads and redirects are different events. A downloaded file's offline opens remain unavailable. No PDF JavaScript or external image fetch is required. Document 04 owns collection eligibility, event classifications, access expiry and behavior when measurement is disabled.

### 12.3 Output comparison

For a test export, compare the ordered visible source values with semantic output, the web accessibility tree and extracted PDF text. Normalize layout whitespace and known presentation-only page labels. Preserve actual names, punctuation, quantities, units, dates and the ordered bullet boundaries. A string search alone cannot detect a reordered experience section or a duplicated continuation.

Check a unique private canary across markup, page data, PDF text, file metadata, bookmarks, accessible labels and link annotations. Inspect direct or redirected destinations by approved placement, including links that wrap. If an approved tracked URL changes the visible label, the renderer has violated the separation between content and delivery.

## 13. Compatibility

### 13.1 Version boundaries

| Version | Changes when | Required response |
|---|---|---|
| Source | Master record changes | Review affected bound fields only |
| Draft | An accepted edit, preference or structural change is saved | Reject stale writes and stale proposals |
| Design | Layout, component settings, theme choice or page rules change | Rebuild the placement lookup and invalidate affected measurements |
| Registry or schema | Component contract or serialized form changes | Pin the old dependency or migrate through an explicit plan |
| Template or theme | A new saved version is created | Offer a preview. No automatic upgrade in existing resumes |
| Renderer | Browser, asset bundle, layout implementation or fonts change | Re-run visual and extraction checks. Preserve actual distributed bytes |
| Revision and distribution | Reviewed content is frozen or a new copy is issued | Keep old revisions stable and create separate delivery identities |

### 13.2 Example migration

Assume ProjectBlock version 1 stored one `showLinks` setting and version 2 uses individual Link children. A migration can enumerate only the already selected approved links. Generate a stable slot for each, preserve existing placement mappings and carry the former visibility into the new form. If the old group was hidden, every resulting link remains hidden. A new link on the master profile cannot enter the resume through migration.

Run the migration on a copy. Compare text, field source keys, placement captions, locks, hidden groups, destinations, resolved tokens and page count. If a slot is ambiguous, preserve it for owner review. Applying the same migration to an already upgraded version must add no nodes. The engine records the source and target versions and a mapping sufficient to inspect the change.

For an unsupported historical dependency, retain the original approved output for authorized viewing. An upgrade creates a new draft or design version. Never rewrite an old PDF to demonstrate compatibility.

### 13.3 Failure behavior

| Failure | Safe owner experience |
|---|---|
| Template missing a required implementation | Preserve the draft. Identify the missing type and show an available migration |
| Invalid token reference | Keep the last valid saved theme. Highlight the reference path |
| Removed field or changed privacy policy | Withhold affected content, suppress unauthorized previews and ask the authorized owner to resolve the binding |
| Model disconnected | Preserve manual editing, template selection, preview and eligible distribution |
| Render job interrupted | Retry with the same reviewed package and link plan. One attempt may activate the artifact |
| Analytics unavailable | Continue authorized delivery when destination and access can be verified. Report the measurement gap separately |
| Stale preview after a font change | Discard the stale plan, remeasure and request review of changed page breaks |

## 14. Verification

### 14.1 Example checks and implementation evidence

Use the JSON examples in this document as small design fixtures. They define the registry, F1 tree, field overrides, company theme, portable template, recipient fragment and paper-size boundary. They do not represent the entire production schema.

**Design checks performed.** All seven JSON examples parsed. The F1 tree had 16 reachable nodes with unique parents below the root and seven distinct placements. The two summaries referenced the same master field and carried different replacements. Checks found no sample personal identifiers in the portable template. The example theme reset, contrast calculations, two synthetic page plans and repeated-link counts matched their expected results.

**What requires a running product.** Test owner and delegated permissions, true storage isolation, multi-device recovery, live fonts, shaping, keyboard navigation, print fidelity, PDF structure and extraction, concurrent publication, model calls and analytics delivery. The synthetic page heights establish the expected algorithmic result only.

### 14.2 Product acceptance matrix

| Test | Engine check | Evidence required from implementation |
|---|---|---|
| T01 - First resume | Use a student identity, degree and project without employment | Mobile preview and exported page have no empty heading, default filler or unused separator |
| T02 - Fork isolation | F1 and F2 select different achievements, summaries and matching preferences | Compare master records, both drafts, changed fields and effective filters after a save |
| T03 - Private fields | Inject a private test phrase and a selected manual-only field | No private phrase in recipient output or AI context. Manual-only text appears only where permitted |
| T04 - Design reuse | Switch themes, apply the sidebar recipe to a student and reopen a local style change | No copied identity, no lost degree, original theme unchanged and recovered nested layout |
| T05 - Output quality | Render both paper sizes, long paragraphs, wrapped links and mixed scripts | Page images, text extraction, annotation checks, font coverage and reading sequence |
| T06 - Revision history | Freeze A1 at 28%, correct to 26% and issue a new revision | Original artifact remains unchanged. Only the reviewed revision contains the correction |
| T07 - Measurement controls | Build clean and tracked link inventories for the same revision | Direct links stay direct and switching off analytics preserves authorized destinations |
| T08 - Event counts | Use two project links, a second placement, a repeat and a replay | Distinct occurrence mapping and expected first and repeat counts from document 04 |
| T09 - Assisted draft | Ask a delegated client to create a draft, unlock a field and approve its own change | Valid creation stays private. Denied writes leave locks, draft version and distribution list unchanged |
| T10 - Recovery | Move by keyboard, retry a failed save and simulate two tabs | Order and focus survive, one operation is applied and unsaved text remains recoverable |
| T11 - Context and search | Change per-fork exclusions and approved aliases | Selected blocks stay intact. Matching changes only within the authorized scope |
| T12 - Wording isolation | Exercise hide, show, reset, move, fork and restore for every descriptive record family | Every bound field still points to its corresponding master field. Original local text remains distinct |
| T13 - Reuse and conflicts | Save a summary option from v4, change to v5, switch templates and replay a proposal | Option needs review. Independent local edits persist. The stale proposal cannot apply |
| T14 - Evidence quality | Present coursework, actual employment and an unknown credential expiration | No inferred hands-on claim, current status or formal title. No achievement folded into another field |
| T15 - Web and MCP parity | Resolve the same permitted selections and then revoke a grant mid-request | Equivalent eligible content, no restricted snippets, active locks and no stale proposal acceptance |
| T16 - Hosted PDF | Load the approved PDF, navigate and explicitly download | Viewer uses the frozen artifact. A byte-range request is not counted as a second download |

### 14.3 Regression scenarios from the architecture review

| Finding | Gate before sign-off |
|---|---|
| R01 - One source | Reject multiple source fields, project-to-summary substitution and a saved option from another project. Verify direct master references after a second fork |
| R02 - Command authority | Reject delegated unlock plus rewrite atomically. A proposal for an unlocked permitted field remains possible |
| R03 - Persistent design | Save a nested layout, custom color and hidden C1 wording. Reopen, fork, reset the copy and restore the original. Check all settings and IDs |
| R04 - Fork preferences | Warm both search caches. Pin P1 in one fork and exclude it in the other. Invalidate pending work on a relevant change. Verify restrictions win |
| R05 - Link occurrence | Track Demo and Repository independently, including a multiline label, a duplicate event and a fresh distribution |

### 14.4 Boundary cases for the rendering team

- Fit a block exactly at the final usable line, then add one line. Check page count and confirm no empty trailing sheet.
- Use an empty sidebar, a sidebar longer than the main region and two long columns. Verify the reading sequence under each fallback.
- Replace the primary font with a wider approved fallback while a preview is pending. A stale result must never overwrite the newer layout.
- Reorder a bullet whose text is identical to another bullet. Compare their IDs and edit only one.
- Place the same P1 overview twice, override only the highlight and hide the shared field. Neither caption may appear.
- Remove a component from the catalog while a historical artifact exists. Verify that the artifact remains viewable under current access rules and that editing requires a supported migration.

## 15. Handoff

**For document 04 - Integrations.** The engine supplies catalog metadata, per-purpose content, independent one-field proposals, stable logical link slots, validated recipient bundles and job diagnostics. Specify the model request and response schemas, client authorization, grant revocation, matching quality tests, publication operations, redirect eligibility and measurement policy. Carry forward the two-link example and the six-request sequence from architecture section 12.2.

**For document 05 - Roadmap.** Schedule executable schema checks, component fixtures for each family, preference and policy tests, render-worker calibration, accessibility review and end-to-end verification. Treat the examples here as inputs for test development. Require evidence from both real web and PDF output before accepting layout fidelity.

**Open product decisions.** D03 keeps A4 as a proposed default with both A4 and US Letter selectable. D07 keeps the one-page goal advisory. Validate them with real documents on the target renderer and owner feedback. A reliable export must preserve approved content regardless of page preference.

## References

The links below support the rendering mechanics and web readability criteria. The TailorFolio component schemas, identity rules, design examples, pagination choices and test fixtures are proposed product contracts.

1. [W3C - Web Content Accessibility Guidelines 2.2](https://www.w3.org/TR/WCAG22/) covers meaningful sequence, contrast, keyboard access, reflow and visible focus.
2. [W3C - CSS Values and Units Level 4](https://www.w3.org/TR/css-values-4/#absolute-lengths) defines the conversion between CSS pixels, inches, millimeters and points.
3. [W3C - CSS Paged Media Level 3](https://www.w3.org/TR/css-page-3/#page-size) describes page dimensions, paper sizes and page areas.
4. [W3C - CSS Fragmentation Level 3](https://www.w3.org/TR/css-break-3/) describes break opportunities, forced and avoided breaks and fragmentation constraints.
5. [Playwright - Page PDF options](https://playwright.dev/docs/api/class-page#page-pdf) documents print media, page-size preference, scaling and background settings.
