# `backend/src/TailorFolio.Public/`

Supplies recipient-facing controllers to the API host.

- `Controllers/`
  - [`HealthController.cs`](../../../../../../backend/src/TailorFolio.Public/Controllers/HealthController.cs) - Allows anonymous `GET /health/live` with HTTP 204 and an empty body.
- [`TailorFolio.Public.csproj`](../../../../../../backend/src/TailorFolio.Public/TailorFolio.Public.csproj) - Builds the recipient controller library with Application and Contracts references and no owner API or database adapter.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Public/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Public`.
  - [PublishedResumeController.cs](../../../../../../backend/src/TailorFolio.Public/Controllers/PublishedResumeController.cs) - Serves the published recipient bundle without authentication or a private revision lookup.
  - [RecipientDistributionController.cs](../../../../../../backend/src/TailorFolio.Public/Controllers/RecipientDistributionController.cs) - Returns active share bundles, PDF access metadata and approved unmeasured redirects and authorizes inline PDF ranges and optional attachments with cache, referrer and indexing controls. Serves PDF redirects independently of optional recording and honors opt-out, GPC, DNT and prefetch signals. Exposes the measurement notice, consent, raw page request, foreground, transparent pixel and direct web link intake endpoints and hosted viewer consent, start and page visibility intake. Records an opted-in download request after opening the attachment.
- `Measurement/`
  - [WebMeasurementContexts.cs](../../../../../../backend/src/TailorFolio.Public/Measurement/WebMeasurementContexts.cs) - Issues automatic grants without pixels or reusable sessions for a configured policy. Otherwise issues short-lived notice challenges and verifies purpose-bound recipient consent against current web share eligibility, and issues expiring session handles and optional pixel tickets for admitted requests.
  - [MeasurementTickets.cs](../../../../../../backend/src/TailorFolio.Public/Measurement/MeasurementTickets.cs) - Protects a share, artifact and approved slot for a PDF redirect. Reads bounded tickets with their application Data Protection purpose.
  - [ViewerMeasurementContexts.cs](../../../../../../backend/src/TailorFolio.Public/Measurement/ViewerMeasurementContexts.cs) - Includes selected link requests in automatic notices. Separates automatic PDF grants from explicit consent tickets and verifies both for the current hosted PDF artifact and grants the eligible measurement signals.
