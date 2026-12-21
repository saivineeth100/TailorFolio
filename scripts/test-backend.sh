#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../backend"

# Each integration assembly starts its own Aspire database and checks EF migrations.
mkdir -p TestResults
results=$(mktemp -d "$PWD/TestResults/run.XXXXXXXX")
export DOTNET_COVERAGE_TELEMETRY_OPTOUT=1
dotnet tool run dotnet-coverage collect --settings ../scripts/dotnet-coverage.xml \
  --output-format cobertura --output "$results/coverage.xml" \
  dotnet test --no-build --logger trx --results-directory "$results"
python3 ../scripts/check-results.py "$results"
