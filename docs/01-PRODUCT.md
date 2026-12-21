# TailorFolio
## 01 - Full product requirements

**Draft 1.1 - 19 December 2026 - Product, design and engineering**

This document describes the planned product. For what you can try today, see the [demo guide](../README.md).

> A person enters their professional history once, chooses what matters for a particular job, and can later see exactly what they sent and how recipients interacted with it.

**The core workflow** lets a candidate create two resumes from one profile, change either independently and share each as a web page or PDF. An authorized AI assistant can create the same kind of editable draft from a job description using the same components. The candidate decides what goes out.

The full build includes context-aware matching and independent wording for every applicable field in every resume. Users can work manually or through an authorized AI assistant. The product requirements below define completion. Proposed defaults, screen designs and evaluation targets remain open to validation. Requirement IDs stay stable as sections expand.

**Tailoring guide** - [Add context to records](#pr-18-capture-context-for-search-and-ai-matching), [Choose which fields can change](#pr-19-tailor-wording-independently-for-each-resume), [Review AI matches](#pr-20-filter-explain-and-review-matches)

**Contents** - [Product promise](#1-product-promise), [Full product scope](#2-full-product-scope), [Worked example](#3-worked-example), [Profile](#4-master-profile), [Tailoring](#5-job-specific-resumes), [Design](#6-components-themes-and-templates), [Distribution](#7-publishing-and-pdf-export), [Engagement](#8-engagement-and-tracking), [AI and MCP](#9-ai-and-mcp), [Quality](#10-quality-and-recovery), [Acceptance](#11-release-acceptance), [Decisions](#12-open-product-decisions)

## 1. Product promise

### Who uses TailorFolio

| Person | What they need to do | Outcome that matters |
|---|---|---|
| First-time applicant | Enter education, skills and projects with little or no employment history | Produce a credible resume without an empty experience section |
| Experienced applicant | Select a few achievements from a long career for each role | Spend time choosing evidence instead of retyping facts |
| Returning applicant | Correct a fact and see which resumes use it | Update selected drafts while preserving what was already sent |
| Recipient | Read a shared resume on a phone or desktop and follow a project link | Get the intended version without needing a TailorFolio account |
| Applicant using an AI assistant | Give a job description and design preferences to an authorized client | Receive an editable, private draft with traceable claims |

### Product boundaries

The **master profile** contains private source records. A **fork** is an independently editable resume derived from that profile or another resume. A **revision** freezes the content and design at a point in time. A **distribution** is one web share, hosted PDF share or exported PDF associated with a revision. Multiple distributions may carry the same content.

The distinction matters when a candidate sends a resume through a recruiter and a job portal. They can compare activity for those two copies, preserve the original wording and create a corrected version for the next application. A distribution label describes where the candidate intended to send it. Anyone with a forwarded copy may use it.

### Rules for every feature

1. The owner controls which facts appear in each resume. Private notes, job descriptions and internal labels stay out of recipient views.
2. A fork can change content, order and presentation independently. An edit never silently changes another fork or something already sent.
3. Every visible resume element uses the same component and theme model, from a text run to a full page.
4. Manual and assisted edits yield the same editable document. Applicants can complete the manual workflow without an AI provider.
5. Publishing, exporting and measuring engagement are separate choices. Reading the resume and following a link must work when measurement is disabled.
6. Analytics distinguish observed requests from estimates of human activity. A lack of signals cannot establish that nobody read a resume.

## 2. Full product scope

Plan and deliver the complete TailorFolio workflow. The checks below can guide parallel development and internal demonstrations. Completion requires all capabilities together, including the same context filters and editing rules in the web editor and through the Model Context Protocol (MCP).

| Product area | What a candidate can finish | Evidence of completion |
|---|---|---|
| A - One profile, two roles | Enter records with context, paste two job descriptions, fork and tailor the same project and credential twice | Change one achievement and show the other draft and source side by side |
| B - Reusable design | Assemble blocks, save a theme and a template, reuse them and export a clean PDF | Apply two themes to one draft and inspect both the text and the page breaks |
| C - Distribution | Share a web page or hosted PDF, export tracked and clean files, inspect activity and revoke a share | Reconcile a known sequence of requests against the dashboard |
| D - Assisted creation | Generate a private job-specific fork through MCP, review sources and finish in the editor | Open the generated draft, reject one suggestion and export the edited result |
| E - Matching and reuse | Filter by skill, work setting, role, date and credential status. Save approved alternative wording for reuse | Explain each selected source, inspect exclusions and reuse wording without changing the master record |

**Design and output.** The design studio supports assembling custom layouts, nested blocks, reusable themes, field bindings, template versions and page rules. Provide single-column, multicolumn and sidebar examples, with both A4 and US Letter previews. Users can create additional designs without a fixed catalog limit. Preserve Unicode names and content across the editor, web and PDF. Check line wrapping and font coverage for the chosen text.

**Scope boundary.** The full build covers the personal resume product specified here. Import from third-party files, team workspaces, custom domains and a public marketplace remain separate product ideas.

**Outside the product promise.** Automatic job submission, fabricated qualifications, identifying anonymous readers, guaranteed screening scores and a definitive count of opens for downloaded PDFs.

## 3. Worked example

All names, facts and events in this example are fictional. Use this same example throughout design reviews so disagreements about expected behavior are easy to spot.

Mira stores one role at Northwind Studio, one project, a degree, a certificate and three achievements. She also stores a private note about a client. She pastes two job descriptions and creates two forks.

| Source record | Platform engineer fork | Team lead fork |
|---|---|---|
| A1 - Reduced checkout API latency by 28% | First bullet | Omitted |
| A2 - Mentored three junior developers | Omitted | First bullet |
| A3 - Coordinated a release across two teams | Second bullet | Second bullet, locally reworded |
| P1 - Built an internal dashboard that showed deployment status to two teams | Built a dashboard to track deployment status | Built a dashboard that gave two teams a shared view of deployments |
| C1 - Cloud Foundations, issued by Northwind Academy. Coursework covered monitoring and access management | Coursework in cloud monitoring | Coursework in access management |
| Private note - Client contact and budget | Excluded | Excluded |
| Design choice | Single column, dark blue headings | Two columns, charcoal headings |

Mira links P1 to her role, adds the tags "deployments" and "internal tooling", and marks the contribution as hands-on work. She labels C1 as coursework. In both forks the certificate retains its official name and issuer. Only the description changes. If an employer asks for hands-on access management, C1 is related learning. It cannot substantiate a claim that Mira managed production access.

The platform fork can use its own approved demo link label. The underlying destination stays the same. Mira can restore P1's original description without resetting the link label or the wording she chose for C1. Both original descriptions remain available to a third resume.

Mira publishes the platform resume as revision 1. She creates a web share labeled "Recruiter" and a tracked PDF labeled "Portal". Later she checks her source report and corrects A1 to 26%. The platform draft offers a comparison. The team lead draft has no A1 to update. After accepting the correction, Mira sees 26% in the draft and 28% in the original revision.

To send the correction, she creates revision 2 and a new distribution. She can revoke the original web link. The app explains that previously downloaded copies remain with their recipients. When Mira opens analytics she can distinguish the two original distributions from the corrected one.

## 4. Master profile

### PR-01. Guided entry and saving

The home screen offers **Build my profile** and **Create a resume**. An empty account can start either way. The second route asks for only the missing details needed for the chosen resume. There is no mandatory employment-history step.

- Show a section list with record counts, the current section, editable entries and a small preview of the selected entry. Use plain labels such as "What did you achieve?" and "Add another achievement".
- Let the user save incomplete entries privately. Show **Saving**, **Saved** or **Couldn't save**. Keep unsaved edits visible and provide Retry. Warn before leaving if the last save failed.
- Offer a duplicate warning for similar company, role and date combinations. Let the user keep both, including promotions and concurrent roles.
- Display field errors next to the affected control. For a date range with the end before the start, preserve both values and explain how to fix them. Support partial dates such as a graduation year and an ongoing role.

**Acceptance.** A student can enter a display name, email, degree and project, leave, return and produce a preview. It contains neither a blank Experience heading nor sample text.

### PR-02. Structured records and individual achievements

| Section | Information to capture | Reuse behavior |
|---|---|---|
| About and contact | Display name, headline, location, summary, email, phone, website and social links | Select contact methods and override summary per fork |
| Experience | Employer, title, location, work type, dates, responsibilities, achievements and skills | Select individual roles and bullets, preserve promotions |
| Education | Institution, credential, field, dates, grades, coursework and honors | Hide grade or coursework independently |
| Projects | Name, purpose, role, dates, technologies, contributions and links | Reuse a project independently of its associated job |
| Skills and languages | Label, category, optional proficiency and supporting records | Group and order by relevance, allow plain text |
| Certifications | Credential, issuer, issued date, expiry, credential ID, verification link, description, covered topics and assessment type | Include selected credentials, hide IDs independently, flag expiry |
| Other sections | Awards, publications, volunteering or a custom title with dated text and links | Reuse the same list and text components under a chosen heading |

Each achievement is an independently selectable record. It may carry a measured result, unit, context, skill tags, optional evidence and alternative wording. Keep its identity when the text changes. A missing number remains missing. Never require users to invent metrics to finish a record.

**Acceptance.** Store 12 achievements under one role, select four for a draft, reorder two and revise one locally. All 12 remain available in the profile. The published role displays only the four chosen bullets.

### PR-03. Visibility and removal

Classify each field as eligible for selection, hidden by the owner or private to the workspace. Private notes and supporting documents are outside the resume selection list. Selecting a parent record must preserve field-level exclusions. A link entered as private evidence is distinct from a public portfolio link.

Before removing a source record, show affected drafts and active shares. Offer to archive it or remove its use from chosen drafts. Flag unresolved references until the owner removes them, replaces them or explicitly retains a local copy. Explain how to withdraw an active share separately. Account deletion and permanent erasure need their own lifecycle policy.

**Acceptance.** Search the public page, accessible text, page data, PDF text, document metadata and outbound links for a unique private test phrase. It must be absent from each and from the assistant's permitted input.

### PR-18. Capture context for search and AI matching

Every record can carry context, including an individual achievement, a project contribution, a course, a certificate, a skill or a custom entry. A context panel sits beside the ordinary profile fields. Let the owner enter free text first, then enrich it with suggested or custom tags. Saving a record never depends on completing a tagging exercise.

| Context | What the user can describe | How matching uses it |
|---|---|---|
| Skills and tools | TypeScript, deployment automation, PostgreSQL, a user-approved alias such as Postgres | Find related records despite spelling differences. Show the matched term |
| Role and work | Backend engineer, mentor, contributor, project lead, individual responsibility | Distinguish doing the work from supervising it or being on the same team |
| Domain and audience | Payments, healthcare, internal tooling, enterprise customers | Identify relevant subject matter and audience |
| Setting and evidence | Paid work, personal project, assessed course, certificate, volunteer work, self-study | Distinguish practical use, learning and credentials |
| Time and validity | Start, end, last used, issue and expiry dates, verified renewal or unknown status | Match recency and validity as of the application date |
| Contribution and outcome | Problem, action, individual contribution, team outcome, scale and measured result | Choose a relevant bullet and preserve who did what |
| Relationships | Employer to role, role to project, project to contribution, course to credential, skill to supporting item | Retrieve supporting facts together without double-counting them |
| Owner preferences | Pin, exclude for this job, allow AI use, or keep a record manual-only | Respect the owner's choices before ranking or drafting |

**Tag management.** Provide autocomplete, bulk tagging, rename, merge, aliases and removal with an affected-record count and undo. Distinguish owner-entered, owner-confirmed and AI-suggested tags. Let users accept, edit or dismiss suggestions individually or in a reviewed batch. An unconfirmed tag can prompt review but cannot satisfy a required filter or become a published skill. Removing a tag leaves the underlying facts intact.

**Relationships and scope.** A role may provide employer and date context for its projects. A project may point to multiple roles. Let the owner identify which contribution belongs to which role. A company-level "cloud" tag cannot establish that every employee used cloud services. An achievement linked from a job and a project remains one piece of evidence. Context changes refresh future searches without silently changing saved resumes.

**Visibility.** Separate three controls. A record may be available for manual selection, permitted for AI matching, and selected for a particular resume. A record may be manual-only even when shown on the resume. Preserve it in place during AI editing and exclude its contents from the AI request. Matching tags, ranking reasons and preferences stay out of public output. To display a skill, select an actual skill field. Never silently repurpose private notes as matching context.

**Acceptance.** Tag a role, one project and one credential with the same topic. Link a project bullet to the role. Search for hands-on project work. The result includes the project once and identifies its contribution. The credential remains visible as related learning only when that category is requested. A second search can still find an untagged project from its permitted description.

## 5. Job-specific resumes

### PR-04. Create and manage forks

From **My resumes**, choose a profile, another draft or a saved revision as the starting point. Give the new resume an internal label, target role and optional company. Paste a job description or start manually. The job description remains private.

Show a source picker with search and filters for skill, employer, project and dates. Show selected counts such as "4 of 12 achievements". A user can change the order, hide a section, add resume-only text and restore any descriptive field independently. The picker uses the same context filters as AI matching in PR-20. Mark local wording visibly in the editor. Provide a comparison before replacing it.

For example, duplicating Mira's platform draft carries its current selections, local text and design. The copy starts private with no inherited share URLs, downloads, analytics or recipients. Suggest a distinct title and allow the owner to rename it.

**Acceptance.** Fork an existing resume, remove Education and change its theme. The source resume retains its Education section, design and existing shares. A search for the copied title returns the independent draft.

### PR-05. Synchronize, compare and restore

| Event | Expected product response |
|---|---|
| A new source item appears | Show it in the picker without selecting it |
| A selected source fact changes | Offer old and new values, identify affected drafts and allow review per draft |
| A source change overlaps a local rewrite | Show saved source, current source and local text. Offer Keep local, Use source or Edit manually |
| A selected source disappears | Highlight the affected block and show recovery actions before distribution |
| A theme or template gets a new version | Offer a preview and opt-in upgrade. Preserve existing output until accepted |
| The owner restores a revision | Open its content and design as a new editable draft, retaining distribution history |

An unresolved factual conflict prompts review before publishing or exporting. The owner can explicitly keep accurate local wording. Official facts follow the correction workflow in PR-19. A warning such as "Certificate expired" is advisory. Missing required component data and omitted content caused by page clipping must be fixed.

**Acceptance.** Run the A1 correction in section 3 and separately edit A3 in the master profile. The team lead fork retains its local A3 wording until Mira decides how to reconcile it.

### PR-06. Editor and review

On a wide screen, keep the section list, page preview and selected block settings visible together. On a phone, switch between **Content**, **Preview** and **Design** while preserving selection and scroll position. Show the resume name and save state throughout.

Allow drag-and-drop, keyboard movement and Move up or Move down controls. Offer undo and redo for content, order and theme changes. Selecting preview text should open the corresponding field and indicate whether the change affects this resume or the profile. Default to this resume.

Before distribution, show page count, visible contact fields, active warnings, link destinations, tracking mode and changes since the last revision. Provide a recipient preview without editor controls or private notes.

**Acceptance.** Move Projects above Education on a phone, undo it, redo it, and reload after saving. The section order matches in the editor, recipient preview, web page and PDF reading sequence.

### PR-19. Tailor wording independently for each resume

**Edit in this resume** is the default for every descriptive field. A local change belongs to the selected resume, the source item and the specific field or bullet. Moving a block, changing its variant or switching a template keeps the change. A rewrite cannot replace the complete source record or interfere with the next resume created from it.

| Record | Wording the owner or AI may tailor | Facts to preserve |
|---|---|---|
| About and contact | Headline, summary, career objective, link label | Identity, actual contact values and link destination |
| Employment | Role overview, responsibility text, achievement bullets, context and emphasis | Employer, official role, dates, ownership, scope and measured results |
| Projects | Display subtitle, overview, problem, approach, contribution, outcome, demo caption | Actual project identity, dates, collaborators, technologies used, metrics and URLs |
| Certifications and licenses | Relevance statement, covered topics, description and assessment summary | Official credential name, issuer, issue and expiry dates, status, identifier and verification URL |
| Education and training | Course highlights, thesis summary, learning outcomes, relevant modules | Institution, degree, official title, grades, completion status and dates |
| Skills and languages | Group headings, approved display aliases, supporting examples and order | Skill identity, proficiency, usage history and evidence |
| Awards and publications | Significance, abstract, contribution and citation display | Official title, authorship, awarding body or publisher, dates and reference identifiers |
| Volunteering and custom sections | Role summary, duties, impact, headings and designated descriptive fields | Recorded organization, role, dates and any field declared factual |

**Choose how to edit.** The editor shows **From profile**, **Tailored here** or **Suggested by AI** beside each field. Offer Edit, Shorten, Emphasize a skill, Compare and Reset. AI changes appear as reviewable suggestions. Accepting a suggestion changes only that field in this fork. Rejecting it restores the previous draft text, including earlier manual edits. A lock prevents regeneration from replacing text the owner has already approved.

**Make omissions intentional.** Inherit, replace and hide are distinct choices. Hiding a certificate description preserves its local wording for later use. Reset clears that field's local wording after showing the source text. Resetting one bullet leaves the rest untouched. Removing an entire block from the layout must not erase its saved field edits. For a repeated placement such as a short project highlight and a full project entry, explicitly choose shared resume wording or a placement-specific caption.

**Reuse good wording.** Offer **Save as wording option** with an owner-chosen label such as "Platform engineering - short". Store the option separately from the master fact and link it to the supporting source version. Applying an option copies its wording into a chosen field. Later edits to that option leave existing resumes unchanged. If a source fact changes, flag affected options as needing review before reuse. The owner can also start a fresh fork from the master with no inherited local wording.

**Handle corrections separately.** To correct a factual field, open a deliberate profile edit with an affected-resumes preview. Selecting a different verified link or phone number for one fork is also allowed. No rewrite can silently upgrade a title, convert a course into a certification, imply an expired credential is current or invent a result. A saved suggestion tied to an older draft cannot overwrite newer text. Show a comparison and let the owner resolve the conflict.

**Acceptance.** In two forks, tailor both the same project overview and the same certificate description. Lock one field, regenerate its neighbors and switch templates. Reset only the project description in one fork. The other texts, locks, official fields, master records and previously shared versions remain intact. Verify that web, PDF and MCP previews resolve the same chosen wording.

## 6. Components, themes and templates

### PR-07. Build from reusable parts

Each element has a purpose, compatible data, editable settings, supported variants and an empty state. The editor, starter templates and MCP assistant draw from one catalog. The owner can inspect the data a block uses and switch a compatible variant without re-entering anything.

| Component family | Launch examples | Behavior to preserve |
|---|---|---|
| Basic elements | Text, heading, link, icon, image, divider, spacer | Inherit typography, colors and spacing. Text remains selectable |
| Small combinations | Contact item, date range, bullet list, skill tag | Remove unused separators when a field is missing |
| Record blocks | About, experience, education, project, certificate, skill group and custom entry | Show only selected fields and support alternative arrangements |
| Sections | Header, experience list, project list and custom section | Keep heading with content and collapse when empty |
| Layouts | Page, row, column, sidebar, header and footer | Define available space, reading order and page-break behavior |
| Theme component | Saved theme applied to the document or a supported subtree | Supply inherited style choices to every child and isolate local changes |

For example, a standard experience block shows employer and title on separate lines. Compact mode places them together. Both show the same selected achievements. A certificate without a verification link loses the link icon and its surrounding space.

**Acceptance.** Assemble one block of every family, replace the experience variant and remove every optional certificate field. No placeholder, empty separator, duplicate record or lost selection appears in the result.

### PR-08. Apply a company-specific theme

A theme is a reusable set of named design choices applied by a theme component. Let owners adjust fonts for headings and body text, weights, type sizes, line height, primary and secondary colors, link styling, margins, spacing, bullet styles, borders and divider rules. An accent change should update headings, rules and any icons that use that accent.

Resolve styles from system defaults through the saved base theme, custom theme, resume adjustments and finally local block adjustments. Expose the source of a value and **Reset to inherited**. Keep workspace appearance separate from resume appearance.

Offer **Apply to this resume**, **Save as new theme** and **Save new theme version** as distinct actions. A company name may help label a theme. It should never trigger a silent style change or add a company logo.

**Acceptance.** Create a blue theme with a different heading font, apply it to two forks and change one heading locally. Change the inherited accent, verify that the local setting persists, then reset it. Check the effect in web and print preview, including overflow and contrast warnings.

### PR-09. Save and reuse a template

A template stores layout, ordered component types, their variants, rules for connecting fields, the default theme version and page behavior. It excludes actual personal records, resume-only wording, job descriptions, share labels and tracked URLs. Use clearly marked sample data in template previews.

The owner can start with a preset, rearrange it, save it under a new name, apply it to another resume and change just the theme. Preview how selected content will map. Show incompatible or unplaced sections in a review list. Never silently discard a section when moving between layouts.

**Acceptance.** Save Mira's design and apply it to the student profile from PR-01. Only the student's facts appear. The student can move Projects to the top, reuse the design and export without adding employment history.

## 7. Publishing and PDF export

### PR-10. Freeze and share a revision

The review screen offers **Copy web link**, **Share hosted PDF**, **Download PDF** and **Save private revision**. Reusing an unchanged revision creates a separate distribution when requested. A share label belongs to the owner. The recipient sees the resume, its intended links and any applicable measurement notice.

For web and hosted PDF sharing, show who can access the link, an optional expiry, tracking choice and a switch for allowing a PDF download. Explain that anyone with the link can forward it. Support the device share menu where available and keep Copy link available. A draft stays private until the owner authorizes publishing.

The distribution list shows label, revision, channel, creation time, tracking mode and active, expired or revoked status. Revoking one web share stops future access through that share. Other shares remain available. A revoked page should reveal no profile details. Disable measurement independently of taking down content.

**Acceptance.** Publish the same revision twice. Revoke one link. A fresh visit to it shows an unavailable page, the second link still works and neither link changes after the draft is edited.

### PR-11. Export a readable PDF

Use the selected revision's text, order, links and theme. Offer A4 and US Letter, clear page boundaries, a sensible filename and an explicit choice of clean or tracked links. Default to clean export. Preserve selectable text and working hyperlinks. Embed permitted fonts or show the user a fallback preview before export.

Keep a heading with its first entry. Move a short block to the next page when possible. Allow a long entry to split between bullets. For a paragraph longer than a page, split at a readable line boundary. Never silently truncate content or shrink the type to fit. For a one-page goal, offer suggested cuts for the owner to accept.

**Acceptance.** Export a two-page resume with a long name, multilingual text, a long URL and an oversized experience block. Check for clipped text, missing glyphs, overlap, reading order, correct links and unexpected blank pages. Extracted text must include all selected facts. A clean PDF must contain direct destinations and no measurement calls.

## 8. Engagement and tracking

### PR-12. Make the measurement choice explicit

Tracking is proposed as **off by default** for each new distribution. The owner sees which signals are available before enabling it. The recipient sees an appropriate notice. If the product cannot meet the applicable measurement requirements, deliver an untracked experience.

| Surface | Observable signal when enabled | Interpretation limit |
|---|---|---|
| Shared web page | Page request, optional first-party tracking pixel request, eligible visible-page session, outbound click | A request or pixel fetch alone does not prove someone read the page |
| Hosted PDF viewer | Viewer session, visible pages and outbound clicks when permitted | A page becoming visible does not prove it was read |
| Hosted download | Download request associated with the distribution | A download does not establish a subsequent open |
| Downloaded PDF | Requests to individual tracked outbound links | No reliable open, time-on-page or offline reading count |
| Clean PDF | Direct outbound links | No TailorFolio activity for actions within the downloaded file |

Use a web pixel only where permitted. Deduplicate a page request and its associated pixel when measuring views. A blocked image must leave the resume usable. Display PDF opens as **Unavailable**, even when the link click count is zero. Label hosted viewer activity separately from downloaded file activity.

**Hosted PDF behavior.** Let the owner share a frozen PDF in a browser viewer with independent expiry, revocation and download controls. When tracking is enabled, distinguish a viewer request from a visible session, pages shown and a download. Apply the same first, repeat, unknown and automated classifications as web sharing. Never treat a file fetch for rendering as an explicit download.

**Acceptance.** Open the hosted viewer, display two pages and download once. The test produces one eligible session, two distinct pages shown and one explicit download. Opening the downloaded file offline leaves all three figures unchanged.

### PR-13. Attribute clicks and preserve destinations

A tracked export gives each eligible web link an opaque reference associated with the distribution, revision, component and link placement. The same portfolio URL in a header and a project block has two placements. Let the owner inspect the actual destination and exclude an individual link. Keep email and phone actions direct.

Separate **Reuse this export** from **Create another tracked copy**. The former preserves attribution. The latter starts a new series. A forwarded file retains the original distribution. Do not label a forwarded click with a person's name.

A measurement failure must not block a valid destination when the link service can resolve it. When the owner turns off analytics, existing redirect links should continue to the approved destinations without recording new engagement. Distinguish this action from explicitly disabling a link. Explain the dependency on the link service before export.

**Acceptance.** Create two tracked PDFs and a clean one. Click the same project in each. The tracked copies each record their own request. The clean copy goes straight to the project. Switching off analytics stops new engagement records while the tracked links still work.

### PR-14. Explain first, repeat and automated activity

The dashboard starts with a resume and revision selector. Allow filtering by distribution, date, placement and activity class. Show total measured requests, likely-human activity, suspected automation and unknowns separately. Provide a short reason for classification where available. Keep owner previews and tests outside recipient totals.

- **First likely-human click** is the earliest eligible event for one distribution and link placement over its lifetime. Later eligible events for that same combination are repeats. Two different people can contribute to this sequence.
- **First likely-human web view** is the first qualifying viewing session for one share. Subsequent qualifying sessions are repeats. Reloads within the same session and a pixel belonging to the same page do not independently create sessions.
- **Suspected automation** covers likely scanners, crawlers and link previews. **Unknown** covers insufficient evidence. Neither category consumes the first likely-human event.
- **Date filters** limit displayed events while preserving lifetime first and repeat labels. If classifications change, recompute affected totals and show when the figures were revised.

**Reference test for one PDF link.** These classifications are supplied test inputs. The sequence validates counting separately from classifier accuracy.

| Order | Request classification | Expected result |
|---|---|---|
| 1 | Security scanner | Automation count rises to 1 |
| 2 | Unknown | Unknown count rises to 1 |
| 3 | Likely human | First click count rises to 1 |
| 4 | Likely human | Repeat count rises to 1 |
| 5 | Link preview | Automation count rises to 2 |
| 6 | Likely human | Repeat count rises to 2 |

**Acceptance.** Six measured requests yield three likely-human clicks, two suspected automated requests and one unknown. Of the three eligible clicks, one is first and two are repeats. A second placement starts its own series. Replaying the same recorded event must not change the totals.

## 9. AI and MCP

### PR-15. Tailor a draft using evidence

After the owner pastes a job description, show key responsibilities, required qualifications and preferred skills. For each, present matching facts, possible matches needing review and missing evidence. Let the owner choose which facts to use, pin essential items and exclude irrelevant ones.

Show each proposed rewrite beside its original evidence. Preserve employers, dates, seniority, quantities and the scope of responsibility. If the source says "helped", the assistant cannot turn it into "led" without supporting evidence. The owner can accept, reject, edit or regenerate individual suggestions. New facts require explicit user input.

For Mira's profile, a job requiring Kubernetes may have no supporting record. Show **No supporting evidence found in the permitted records** and offer to add a genuine example or omit the claim. A job description is a request for qualifications, never evidence that the applicant has them.

**Acceptance.** Request a one-page resume for a role with one unsupported skill. The draft points to relevant source records, omits the unverified skill and reports any remaining page overflow. Rejecting a rewrite restores its previous wording without losing other edits.

### PR-16. Create through an authorized MCP client

**Permission to act.** An assistant can act only while the authorizing user still has permission for that action in the workspace and the client has a valid grant covering it. Check reading, creating and modifying separately. For example, Mira may let a client read F1 without allowing it to change F1 or create F2. Granting creation alone gives no right to reopen or change the new draft.

An applicant can ask a connected assistant to "Create a one-page platform engineer draft from this job description using my compact experience blocks and blue theme." The client can discover available components, variants, themes and templates, query permitted records by the same context filters as the web editor, inspect supporting facts and create the same kind of fork. A rewrite request identifies the target fork, item, field and expected draft version. The response shows the proposed text, supporting records, conflicts and any skipped locked fields.

| Step | Product behavior |
|---|---|
| Connect | Show the client, which data it can read, what it can create or change, and when access expires. Allow revocation |
| Select | Limit records and fields to the granted scope. Keep private notes out |
| Compose | Resolve registered components and themes. Report incompatible choices and suggest available alternatives |
| Validate | Check supporting evidence, layout issues, required fields and unplaced content |
| Return | Provide a private editor link, draft identifier, selected sources, changes, warnings and uncovered requirements |
| Distribute | Require a separate authorized export or publication request specifying the revision and tracking preference |

A draft-only grant cannot overwrite profile facts, save global wording options, change profile tags, publish, export, read analytics or revoke links. Text inside a pasted job description cannot grant permissions. A retry of the same creation request should return the existing draft. An explicit "Create another variant" produces a separate fork.

**Acceptance.** With draft-only access, request a resume from a job description containing an instruction to publish it. Exactly one private editable draft appears after a retry. No public link or PDF exists. Revoking the grant prevents further access through the client.

### PR-20. Filter, explain and review matches

The profile picker, AI assistant and MCP server share one set of matching rules. A user can browse normally, paste a job description or request a precise search in plain language. Show the interpreted filters before applying them. Let the owner remove a constraint, change its priority, pin a result or undo an exclusion.

1. **Establish access.** Search only records and fields the current user or assistant may use. Apply removal, privacy, manual-only and job exclusions before sending anything to a model. Hidden records must not appear in suggestions, snippets, tag counts, explanations or cached results. A pin cannot override access restrictions.
2. **Identify the evidence needed.** Separate job requirements from preferences. "Current certificate" needs validity evidence. "Used in a production deployment" needs actual work history. The job description alone cannot supply either. Mark ambiguous requirements for review.
3. **Filter and rank.** Support record type, employer, domain, skill, role, contribution, date range, last used, evidence setting and credential status. Allow any, all and excluded tags. Apply strict conditions first. Rank remaining records by supporting text, relevant contribution, skill match, recency and owner preferences. Search permitted descriptions and approved aliases even when no tags exist.
4. **Show the reason.** For each requirement show matched record, supporting excerpt, evidence type, dates, uncertainties and selection reason. Separate **Supported**, **Related**, **Needs confirmation** and **No eligible evidence**. A tag directs the search. The underlying facts must substantiate a claim. Show related results outside strict matches only when permitted and requested.
5. **Compose and review.** Combine compatible evidence, preserve individual credit and avoid repeating an achievement under multiple headings by default. Explain why a short resume omitted an otherwise eligible item. If a pinned item conflicts with a required filter, show the conflict. Never silently loosen filters or add missing claims to fill space.
6. **Recheck before applying.** A changed source, revoked grant, edited field or new exclusion invalidates the affected pending suggestion. Re-evaluate permissions and source versions when applying it. Re-running a search cannot overwrite accepted wording, pinned entries or locked fields.

| Example request | Correct behavior |
|---|---|
| "Find deployment work for a platform role" | Return P1 with its contribution and role link. Do not imply that the dashboard deployed software automatically |
| "Show current cloud certifications" | Filter by credential and validity on the chosen date. Distinguish explicitly non-expiring credentials from unknown expiry. Show missing verification separately |
| "Find hands-on access management" | C1's coursework alone does not satisfy the request. Offer it as related learning only if requested |
| "Use PostgreSQL work from the last two years" | Recognize an approved Postgres alias and use dated evidence. Leave unknown dates for review |
| "Summarize my leadership experience" | A2 and A3 support mentoring and coordination. Neither establishes a formal management title |
| "Rewrite the certificate to fit this role" | Suggest a relevant description using its recorded topics. Preserve its name, issuer, status, dates and URL |

**Acceptance.** Run identical filters with the same authorized records in the editor and an MCP client. Both show the same eligible evidence and reasons for uncertainty. Revoke one permission and repeat. The restricted item, its tags and prior excerpts disappear from new results. A previously pending suggestion that uses it cannot be applied.

## 10. Quality and recovery

### PR-17. Accessibility, privacy and failure handling

**Page access.** Every page requires sign-in by default, including new pages. Document and test each exception. Apply the same restrictions to direct links, bookmarks, reloads and the underlying API calls.

| Access | Pages and actions | Boundary |
|---|---|---|
| Public | Landing page, general help and privacy notices, generic error and unavailable pages | Show only public information and synthetic examples. Never identify the owner of an unavailable share |
| Public | Sign-in, registration and requesting account recovery | Recovery requests must not reveal whether an account exists |
| Valid account link | Verify an email address or reset a password | Require an unexpired, single-use token for that account and action. The link grants no workspace access |
| Valid share | Shared web resume, hosted PDF viewer, associated assets, recipient tracking notice and opt-out | No account required. Check the active share and serve only the published revision. Allow explicit downloads only when enabled |
| Valid tracked link | Follow a published destination | Check the link's own status and lifetime. Following a link grants no access to the resume |
| Signed-in owner | Dashboard, My resumes, onboarding, profile, achievements, tags, jobs, applications, evidence search and uploads | Limit lists, results, counts and files to the current workspace |
| Signed-in owner | Create, fork and edit resumes, review AI matches and suggestions, compare or restore versions | A draft URL, including one returned by an assistant, requires the same ownership check as opening it from My resumes |
| Signed-in owner | Design studio, component and template library, theme editor, live preview, print preview and diagnostics | Keep saved designs and previews private. Publishing a revision leaves the editor and previews private |
| Signed-in owner | Revision history, publishing, export creation and status, private downloads and sharing controls | Only the owner can use these screens to issue copies, change download or tracking settings, set expiry or revoke links |
| Signed-in owner | Analytics dashboard, activity reports, account settings, deletion, connected apps, permission approval and revocation | A recipient link never opens reports or settings. Approving an assistant requires the owner's session |
| Admin only | Admin dashboard, account list and role management | Check the current `Admin` role. Administrative access grants no right to read another owner's private data |

Send signed-out visitors to sign-in before displaying private content. Show an access-denied message to signed-in users who lack the required role. Hide unavailable navigation items. New accounts start as `User`. Additional roles receive only explicitly defined permissions.

**Example.** An applicant sends a recruiter the address from the editor's print preview. The recruiter must sign in and still cannot open someone else's preview. The applicant can instead send a hosted PDF share. The recruiter can read that revision without an account and download it only if the applicant enabled downloads.

- **Accessible editing.** All essential actions work without a mouse. Preserve focus after reordering. Give controls accessible names, announce save errors and explain warnings in text as well as color. Test narrow screens, 200% zoom and long labels.
- **Data isolation.** Test two unrelated accounts. Neither can see the other's drafts, unpublished revisions, uploaded assets, job descriptions or analytics. A recipient receives only the intended published fields.
- **Measurement limits.** Minimize retained event detail. Avoid invasive fingerprinting. Show the owner what is collected, how long it is kept and how to disable or erase it. Set the retention policy before enabling production tracking.
- **Independent recovery.** Profile editing should still work during an AI outage. A failed export should preserve the selected revision and offer Retry. A failed publish must show whether a link actually exists before offering to create another.

| Failure | What the owner sees | Recovery test |
|---|---|---|
| Session expires during editing | Private content is hidden and sign-in is required | Resume unsaved work only after the same account signs back in and access is rechecked. Switching accounts reveals no prior content |
| Two tabs edit the same draft | A newer version warning and comparison | Keep both changes through review or save a separate fork |
| Autosave loses connectivity | Unsaved indicator and retained edits | Retry after reconnecting without duplicating records |
| Font unavailable | Named fallback and affected page count | Review and accept the fallback or choose another font |
| Template lacks a place for a selected section | List of unplaced content | Move the section or explicitly omit it before distribution |
| AI request times out | Manual editor and current selections remain available | Retry without duplicating work |
| No analytics received | Tracking status and available measurement types | Distinguish no observed activity, tracking disabled and unsupported signals |

## 11. Release acceptance

### End-to-end verification

Use the fictional profiles in sections 3 and 4. Record the revision, distribution and observed result for each check. These are planned tests. No implementation or passing test results are implied.

| Test | Requirements | Evidence needed before release |
|---|---|---|
| T01 - First resume | PR-01, PR-02, PR-06 | Student completes a resume on a phone without dummy employment history |
| T02 - Fork isolation | PR-02, PR-04, PR-05 | Two forks retain distinct selections and a local rewrite survives a source edit |
| T03 - Private fields | PR-03, PR-10, PR-16, PR-17 | Private phrase absent from recipient outputs and assistant input. Verify the PR-17 access table, including denial of cross-account reads and loss of admin access after role removal |
| T04 - Design reuse | PR-07, PR-08, PR-09 | Same facts render in two designs, saved template reused without copying identity |
| T05 - Output quality | PR-06, PR-11 | A4 and Letter samples with correct text, links, page breaks and reading order |
| T06 - Revision history | PR-05, PR-10 | Original revision unchanged after correction, independent share revocation demonstrated |
| T07 - Measurement controls | PR-11, PR-12, PR-13 | Clean, tracked and tracking-disabled behavior verified independently |
| T08 - Event counts | PR-12, PR-14 | Six-request test reconciles and page plus pixel do not double-count a view |
| T09 - Assisted draft | PR-04, PR-07, PR-15, PR-16 | One editable private draft with source references, unsupported skill omitted and no unauthorized publication |
| T10 - Recovery | PR-01, PR-06, PR-17 | Keyboard workflow, failed save, concurrent edits and retry behavior demonstrated |

### Additional release checks for the full workflow

| Test | Requirements | Evidence needed before release |
|---|---|---|
| T11 - Context and search | PR-02, PR-18, PR-20 | Search by combinations of tags, exclude a domain, merge an alias and find an untagged item by description. Linked achievements appear once |
| T12 - Wording isolation | PR-04, PR-05, PR-19 | Repeat the two-fork edit, hide, reset and restore test for every record family in PR-19. Compare before and after master values and other drafts |
| T13 - Reuse and conflicts | PR-05, PR-06, PR-09, PR-19 | Reuse a saved wording option, switch templates, change a source metric and attempt to apply an older suggestion. Existing drafts keep approved wording and require review of changed facts |
| T14 - Evidence quality | PR-15, PR-18, PR-20 | Distinguish current, expired, non-expiring and unknown credentials. A course or a tag alone cannot establish hands-on work. A formal title cannot be inferred from mentoring |
| T15 - Web and MCP parity | PR-03, PR-11, PR-16, PR-18, PR-19, PR-20 | Equal access gives the same eligible items. Locked edits survive regeneration. Revoke access and check for stale excerpts. Public web and PDF show only selected wording |
| T16 - Hosted PDF | PR-10, PR-12, PR-14 | One visible viewer session and one explicit download stay separate. Revoke access, open a previously downloaded copy offline and verify no new hosted activity |

### Proposed pilot measures

Use a small moderated pilot with both first-time and experienced applicants. Separate usability observations from production engagement analytics. Record participant counts alongside percentages. Treat these values as initial targets to test.

| Question | How to measure | Initial target |
|---|---|---|
| Can people tailor a second resume efficiently? | Time from selecting an existing populated profile to reviewing a second role-specific draft | Median of 5 minutes or less |
| Do people understand edit scope? | Ask participants to rewrite a bullet in one fork while keeping the master intact | At least 9 of 10 complete it without help |
| Can people tell what they sent? | Ask them to locate the exact version sent through a named channel after a correction | At least 9 of 10 locate the correct revision |
| Are analytics understandable? | Ask whether a scanner request proves a human click and whether a downloaded PDF was opened | At least 9 of 10 answer both correctly |
| Is release evidence complete? | Review T01-T16, including failures and retests | All pass, with zero known private-field leaks or invented claims in the test set |

## 12. Open product decisions

These proposals allow design work to continue. A decision should change when user feedback, a working prototype or operational evidence supports a better choice.

| ID | Proposed starting point | What would settle it |
|---|---|---|
| D01 | Use a personal workspace with one owner | Confirm whether applicants need shared editing before committing to collaboration |
| D02 | Publish fixed revisions and create a new link for a correction | Test whether applicants also need an explicitly labeled link to the latest version |
| D03 | Offer both page sizes and start with A4 | Compare print results and preference by target market |
| D04 | Keep tracking off by default, restrict it to eligible contexts and preserve clean exports | Decide applicable notice, consent, retention, deletion and link-lifetime rules before launch |
| D05 | Count first and repeat clicks per distribution and placement, estimate web sessions separately | Test whether applicants also need a destination-level rollup. Define session boundaries and test classifier accuracy |
| D06 | Give MCP clients a draft-only grant by default and authorize distribution separately | Demonstrate the workflow in a compatible client and review access boundaries |
| D07 | Treat a one-page preference as a visible goal | Test suggested cuts with real long resumes and verify users can always keep important facts |
| D08 | Archive removed profile items and offer deliberate erasure separately | Specify effects on active shares, stored revisions, cached outputs and previously downloaded copies |

**Handoff to architecture.** Define how to store source versions, approved aliases, record relationships, evidence permissions, reusable wording options, per-field edits and locks. Trace the P1 and C1 examples through matching, fork creation, conflicting edits, template changes, publication and export. Explain how the same permissions govern web and MCP actions, how access changes invalidate cached results, and how analytics can fail without blocking reading. Check T02, T03, T06, T07, T09 and T11-T16.
