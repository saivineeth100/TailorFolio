#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

# The hosted runner is Linux x64. Other platforms can supply actionlint on PATH.
version=1.7.12
if [[ $(uname -sm) == "Linux x86_64" ]]; then
  tools=$(mktemp -d)
  trap 'rm -rf "$tools"' EXIT
  sha=8aca8db96f1b94770f1b0d72b6dddcb1ebb8123cb3712530b08cc387b349a3d8
  curl --fail --silent --show-error --location --retry 3 \
    "https://github.com/rhysd/actionlint/releases/download/v$version/actionlint_${version}_linux_amd64.tar.gz" \
    -o "$tools/actionlint.tar.gz"
  echo "$sha  $tools/actionlint.tar.gz" | sha256sum --check
  tar -xzf "$tools/actionlint.tar.gz" -C "$tools" actionlint
  "$tools/actionlint"
else
  actionlint
fi

(cd frontend && npm audit --include=dev --audit-level=high)
# Check transitive packages, including audit feed failures, in the locked graph.
(cd backend && dotnet restore --locked-mode -p:NuGetAudit=true -p:NuGetAuditMode=all \
  -p:NuGetAuditLevel=high -warnaserror:NU1900,NU1903,NU1904,NU1905)
