# `backend/src/TailorFolio.Application/`

Defines matching operations, batch validation, work leases and the shared catalog query.

- `Distribution/`
  - [DistributionLinks.cs](../../../../../../backend/src/TailorFolio.Application/Distribution/DistributionLinks.cs) - Defines link occurrence choices and the owner-visible plan.
  - [DistributionLinkOrigin.cs](../../../../../../backend/src/TailorFolio.Application/Distribution/DistributionLinkOrigin.cs) - Validates the public origin used to embed links in portable PDFs.
  - [IDistributions.cs](../../../../../../backend/src/TailorFolio.Application/Distribution/IDistributions.cs) - Defines owner issuance, withdrawal, private PDF export and anonymous bundle, PDF access and PDF delivery contracts.
  - [ISharePdfFiles.cs](../../../../../../backend/src/TailorFolio.Application/Distribution/ISharePdfFiles.cs) - Stages approved bundles and reopens private PDFs by assigned job.
  - [IPublishedResume.cs](../../../../../../backend/src/TailorFolio.Application/Distribution/IPublishedResume.cs) - Reads the explicitly published recipient bundle for the homepage.
- `Catalog/`
  - [`CustomComponents.cs`](../../../../../../backend/src/TailorFolio.Application/Catalog/CustomComponents.cs) - Defines the expected version, operation key and declarative payload for immutable workspace components.
  - [`IComponentCatalog.cs`](../../../../../../backend/src/TailorFolio.Application/Catalog/IComponentCatalog.cs) - Defines the asynchronous storage contract for reading built-in keys and scoped custom definitions. Persistence implements it in `ComponentCatalog.cs`.
  - [`ListComponents.cs`](../../../../../../backend/src/TailorFolio.Application/Catalog/ListComponents.cs) - Defines `catalog.read`, checks cancellation before storage access and combines supported built-ins with the caller's latest authorized custom versions.
- [`TailorFolio.Application.csproj`](../../../../../../backend/src/TailorFolio.Application/TailorFolio.Application.csproj) - References Domain and ResumeEngine so use cases can enforce version compatibility without depending on a database or host.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Application/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Application`.
- [IAccountMail.cs](../../../../../../backend/src/TailorFolio.Application/IAccountMail.cs) - Defines account code delivery.
- `Operations/`
  - [Commands.cs](../../../../../../backend/src/TailorFolio.Application/Operations/Commands.cs) - Defines versioned requests, safe receipts, normalization, fingerprints and atomic print default changes.
  - [IWorkQueue.cs](../../../../../../backend/src/TailorFolio.Application/Operations/IWorkQueue.cs) - Describes scoped dispatch, claim, failure and completion using a lease token.
  - [Processor.cs](../../../../../../backend/src/TailorFolio.Application/Operations/Processor.cs) - Dispatches and claims one scoped job and distinguishes failed processing from rejected activation.
- `Drafts/`
  - [IDrafts.cs](../../../../../../backend/src/TailorFolio.Application/Drafts/IDrafts.cs) - Defines owner draft creation, sample seeding, fork, list, snapshot, comparison and edit contracts. Explains how effective text and retained replacements relate to the accepted version.
  - [IDesignStudio.cs](../../../../../../backend/src/TailorFolio.Application/Drafts/IDesignStudio.cs) - Defines the owner studio library, sample previews, versioned component palette and candidate layout operations.
  - [DraftDesigns.cs](../../../../../../backend/src/TailorFolio.Application/Drafts/DraftDesigns.cs) - Defines the draft-local document, placement captions, version commands and conversion to a draft-scoped engine tree.
  - [DraftDocumentPreview.cs](../../../../../../backend/src/TailorFolio.Application/Drafts/DraftDocumentPreview.cs) - Defines private preview queries tied to the active draft and design versions.
  - [IDraftRevisions.cs](../../../../../../backend/src/TailorFolio.Application/Drafts/IDraftRevisions.cs) - Defines review, freeze, history, recipient bundle, restore, component upgrade preview and reverse source lookup contracts.
  - [DraftEdits.cs](../../../../../../backend/src/TailorFolio.Application/Drafts/DraftEdits.cs) - Defines atomic draft commands, item order, source reviews, wording options and fork preferences.
- `Profiles/`
  - [IProfiles.cs](../../../../../../backend/src/TailorFolio.Application/Profiles/IProfiles.cs) - Defines editor writes, page size, scoped reads, history and exact source references.
- `Matching/`
  - [Ranking.cs](../../../../../../backend/src/TailorFolio.Application/Matching/Ranking.cs) - Defines the search contract, tag filters, evidence strength before literal or alias tie-breaking, interval overlap, credential states, draft ranking preferences and deterministic ordering.
  - [InterpretRequirements.cs](../../../../../../backend/src/TailorFolio.Application/Matching/InterpretRequirements.cs) - Validates manual or provider criteria, preserves the job revision and distinguishes unassessed criteria from evidence gaps.
  - [LocalJobParser.cs](../../../../../../backend/src/TailorFolio.Application/Matching/LocalJobParser.cs) - Extracts English clauses locally and marks ambiguous priorities for review.
  - [IMatchingContext.cs](../../../../../../backend/src/TailorFolio.Application/Matching/IMatchingContext.cs) - Defines private jobs, current and individual evidence settings, exclusions, versioned edits, vocabulary previews and undo.
- `Proposals/`
  - [GenerateProposal.cs](../../../../../../backend/src/TailorFolio.Application/Proposals/GenerateProposal.cs) - Sends one source field to a rewriter and rechecks the authorized snapshot before returning a candidate.
- `Grants/`
  - [Access.cs](../../../../../../backend/src/TailorFolio.Application/Grants/Access.cs) - Defines exact consent, per-action scopes, reviewed operation constraints, server-resolved commands, delegated caller identity and live check contracts.
