#!/usr/bin/env bash
# Package the same private renderer tested on the isolated print runner.
set -euo pipefail
cd "$(dirname "$0")/.."
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
out=$build/renderer
(cd backend && dotnet publish src/TailorFolio.RenderWorker --no-restore -c Release \
  -p:UseAppHost=false -o "$out/worker")
(
  cd frontend
  [[ $(node -p 'process.platform + "-" + process.arch') == linux-x64 ]]
  [[ $(node -p 'process.versions.node') == "$(cat .nvmrc)" ]]
  node_path=$(node -p 'process.execPath')
  install -m 755 "$node_path" "$out/node"
  cp "$(dirname "$node_path")/../LICENSE" "$out/NODE-LICENSE"
  cp dist/print-worker/3rdpartylicenses.txt "$out/"
  cp render-pdf.mjs print-runtime.mjs print-fonts.mjs "$out/"
  cp -R dist/print-worker/browser "$out/assets"
  # Only ship the renderer dependencies from the locked install, including the native PDF binding.
  for package in @sparticuz/chromium modern-tar playwright-core pdfjs-dist \
    @napi-rs/canvas @napi-rs/canvas-linux-x64-gnu; do
    cp -R --parents "node_modules/$package" "$out/"
  done
  node --input-type=module -e '
    import { approvedBundle, boundaryCases } from "./output-corpus.mjs";
    process.stdout.write(JSON.stringify(approvedBundle(boundaryCases[0])));
  ' > "$out/sample.json"
)
tar -C "$build" -czf renderer.tar.gz renderer
