#!/usr/bin/env bash
# Run without database credentials as the API identity before release activation.
set -euo pipefail
umask 077
dotnet=$1
renderer=$2
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
job=eedf4f76-199a-4e12-9090-f529dcfbec91
"$dotnet" "$renderer/worker/TailorFolio.RenderWorker.dll" "$job" "$stage" \
  "$renderer/node" "$renderer/render-pdf.mjs" "$renderer/assets" <"$renderer/sample.json" >/dev/null
pdf="$stage/${job//-/}/resume.pdf"
pdfinfo "$pdf" >/dev/null
pdftotext "$pdf" - | grep -F 'Engineering team' >/dev/null
echo 'Verified the packaged PDF renderer using a synthetic resume.'
