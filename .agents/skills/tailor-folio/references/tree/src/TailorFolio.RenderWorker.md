# `backend/src/TailorFolio.RenderWorker/`

Stages verified PDFs from one approved recipient bundle in an isolated worker.

- [`Program.cs`](../../../../../../backend/src/TailorFolio.RenderWorker/Program.cs) - Reads a bounded recipient bundle from stdin and stages a checked PDF under a broker-supplied job key.
- [`TailorFolio.RenderWorker.csproj`](../../../../../../backend/src/TailorFolio.RenderWorker/TailorFolio.RenderWorker.csproj) - References only Contracts so the rendering process stays independent of the application and database.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.RenderWorker/packages.lock.json) - Pins the Contracts graph used by the isolated renderer.

- `Rendering/`
  - [BrowserRenderer.cs](../../../../../../backend/src/TailorFolio.RenderWorker/Rendering/BrowserRenderer.cs) - Runs the private browser renderer with a fresh home, no inherited credentials, bounded output and cancellation. Reads the verified page count from the private renderer output.
  - [PdfStage.cs](../../../../../../backend/src/TailorFolio.RenderWorker/Rendering/PdfStage.cs) - Atomically stages the PDF and its manifest with the verified page count and reopens the original bytes on replay.
