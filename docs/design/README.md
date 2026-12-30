# TailorFolio workspace design

**Proposed direction for the [roadmap](../05-ROADMAP.md#workspace-redesign).** Keep the resume visible while people work. Let them recognize a draft by its page, edit a field in context and check the recipient view before sharing.

[Open the interactive study](workspace.html) in a browser. If the repository viewer shows source, download the file first. It runs offline with fictional data. Edits last until reload. Use the MS avatar to explore print preferences, sample administration and sign-out. The sign-in fields are read-only.

## Find the right draft

![My resumes with actual page thumbnails, three private draft names and recent edits](library.png)

Keep **My resumes**, **Master profile** and the account menu in one header. Put **Create resume** beside the page title. Use authorized thumbnails of the saved design, a private name, a layout and a last-edited time when available. Keep actions accessible by keyboard. Hide activity if reliable, authorized data is unavailable. On first use show a short choice between building a profile and trying clearly labeled sample resumes. An empty workspace should never suggest the owner already has activity.

The library shows a preview of each visible draft from its authorized saved content. A saved layout name appears when available. Start a general resume without a job, or use job details and selected profile entries. On narrow screens, use the **Profile section** menu to move directly to a record type.

## Work on the page

![Design mode with section navigation, a large page and an inspector for Experience](editor.png)

Use one toolbar for **Content**, **Design** and **Preview**. Preserve the open draft, selection, local changes and scroll position when switching. Show the save state beside the draft name. Put infrequent actions such as copying and print preferences outside the main action group.

- **Content.** Select a section on the page or in the outline. Show the selected field, its master value and the scope of the edit together. Retain the existing lock, hide, reset, reorder and conflict controls. Make source changes reviewable without replacing local wording.
- **Design.** Keep the page in place. Show layout thumbnails, accent and compatible styles for the current selection. The section default and one role override are separate choices. Preserve a reset path and show the inherited value. Keep theme versions, custom recipes and placement repair available in secondary panels.
- **Preview.** Hide editing controls on the page. Show provisional status, missing placements, overflow and page count when known. Review the exact saved revision and the recipient-safe projection before issuance. A preview never publishes or approves a revision.

The workspace study defines navigation and control placement. The earlier [single column](single-standard.png), [ordered columns](columns-compact.png) and [sidebar](sidebar-timeline.png) studies illustrate document arrangements. Treat all three layouts as independent of the selected Experience style.

W18 puts one set of view controls above the resume. The desktop editor shows a content outline, page and inspector. On a phone, **Edit content** opens the outline and inspector and **Back to page** returns to the reading surface. **Full page** fits the measured pages to the available width.

Content and Design keep their unsaved state when you change views. Resolve pending changes in the original view before changing the other. Both saves use the same draft version. Preview shows the saved design when a new design is pending.

In Design, choose a layout from the gallery and select **Try**. Starter thumbnails share one fictional resume. The trial uses your selected content and keeps your theme unless you choose the template's theme. Review the measured pages, style changes and items that need placement. Cancel returns to the previous design. Apply adds one undoable change, and **Save design to resume** keeps the chosen layout.

Select **Style** beside a field, choose a section or block in the page preview, or use the layout tree. A section default applies to compatible roles unless they have their own style. **Reset to inherited** clears the block choice. The preview shows the effect on the current resume before you save.

## On a phone

| Read and select a section | Change its style |
|---|---|
| ![Readable single-column content view with an Edit content button](mobile-reading.png) | ![Phone tools showing the page layout and Experience scope](mobile-design.png) |

Show the page first. **Reading view** reflows text for reading. **Full page** preserves the paper arrangement at a smaller scale. Selecting a section opens its controls with **Back to page** in reach. Return focus to that section after editing. Never use reading view to judge print fit.

## Visual system

| Element | Starting choice |
|---|---|
| Workspace | Warm background `#F5F6F2`, white surfaces, ink `#152F2A`, secondary text `#586964` |
| Actions | Pine `#09594A` for the primary action, mint `#E1F1E9` for selection, visible focus ring `#B15E1A`. Pair color with text, a check or a distinct outline |
| Typography | Georgia or serif for the brand and page titles, 36-52 px. Use a sans-serif face for 14-16 px controls and body, 13 px supporting text and 16 px phone inputs |
| Spacing | Start with 4, 8, 12, 16, 24 and 32 px. Use 8-10 px control corners, 16 px panels and subtle elevation for paper |
| Desktop | Center the library within 1160 px. Give the editor the full viewport width. Start with 228 px for the outline, a flexible page up to 790 px wide and 304 px for the inspector |
| Responsive behavior | Collapse side panels around 940 px and stack the library at 700 px. Adapt to zoom and content. Use at least 44 px touch targets, keyboard alternatives and reduced motion |

Scope these choices to the application. Render the document with its pinned theme and print fonts. In particular, scope the shared 38rem main width to appropriate reading surfaces. Keep the editor free to use the available width.

The W17 shell uses a shared workspace header and role-aware account actions on private screens. The library, account forms and user management each set their own reading width. The fork editor uses the available viewport. The homepage owns its reading width. Shared print styles use the selected paper size and orientation. The [Chromium check](../../frontend/check-fork.mjs) exercises the workspace header and print settings at phone, tablet and desktop widths.

## Other screens

| Prototype view | What to review |
|---|---|
| Sign-in and administration | A short focused form, recovery nearby and a role-aware account menu. Show identity, access and account status together. Confirm consequential actions |
| Master profile | One record at a time, clear source privacy and an explanation of how changes affect existing resumes. Preserve all record families and field-level eligibility |
| Create resume | Group private job details and chosen sources. Distinguish the private name from the visible headline. Keep the full job, tagging and evidence controls available |
| Review and recipient view | Separate owner review from public reading. Adapt columns to mobile reading order and preserve meaningful link labels. Only the owner's simulation has a return-to-review control |

The public homepage renders the selected revision. The two-column test fixture groups the name, headline, location and labeled links. On wider screens, experience and projects appear alongside the supporting sections. On phones and in browser print, the supporting sections follow experience and projects in the same reading order. The [Chromium check](../../frontend/check-public.mjs) exercises the layout and keyboard order with this fixture.

## Review walkthrough

1. Open Northline Studio and change the first achievement. Switch to Design. Change the page layout, then choose Compact for Experience and Timeline for Northline only.
2. Switch Northline back to the section default. Undo that reset. Change Skills to Text. Save, open a different draft and return to verify the scope.
3. From the master profile, save a new summary. Create a private draft and deselect Projects. Check its preview and recipient view for the new summary, the omitted project and the absence of the private draft name.
4. Repeat on a phone and switch between reading and full-page views. Check that the draft and its style choices survive.

The study demonstrates representative interactions. It simplifies data entry and uses continuous sample pages. Account actions, timestamps and print settings are simulated. It has no backend, PDF renderer or delivery service. Implementation checks must use real permissions, saved records, page measurement and output. Preserve the existing product contracts for controls omitted from this study.
