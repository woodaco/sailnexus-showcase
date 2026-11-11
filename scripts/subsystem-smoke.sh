#!/usr/bin/env bash
# Subsystem smoke runner — exercises the closed-loop scenarios for the
# clustering + adaptive-learning subsystems. Brings up the e2e stack via
# the existing mutex-aware wrapper, runs the three feature categories in
# serial, and surfaces the first red.
#
# Invocation: ./scripts/subsystem-smoke.sh
#
# Exits non-zero on the first failure so CI can short-circuit fast.

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR/.."

# Bring up the E2E stack (mutex-aware — refuses if dev stack is alive).
./scripts/e2e-stack.sh up

# Categories run in dependency order: clusters admin first (data must
# materialize), then adaptive-learning admin (depends on the same dev
# seeders firing), then the public discovery flow.
CATEGORIES=(
  "FullyQualifiedName~Tests.E2E.Features.Admin.Clusters"
  "FullyQualifiedName~Tests.E2E.Features.Admin.AdaptiveLearning"
  "FullyQualifiedName~Tests.E2E.Features.MarketMap.ClusterDiscovery"
)

for filter in "${CATEGORIES[@]}"; do
  echo "::group::E2E filter: $filter"
  if ! dotnet test --no-build -p:SkipE2EStack=true --filter "Category=E2E&$filter"; then
    echo "::endgroup::"
    echo "subsystem-smoke: FAIL — $filter"
    exit 1
  fi
  echo "::endgroup::"
done

echo "subsystem-smoke: ALL GREEN"
