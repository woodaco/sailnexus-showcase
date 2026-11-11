#!/usr/bin/env bash
# Runs every audit script and writes results to cleanup-baselines/<target>/.
# Usage:
#   scripts/audit/run-all.sh                 # writes to cleanup-baselines/
#   scripts/audit/run-all.sh post            # writes to cleanup-baselines/post/

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

TARGET="${1:-}"
OUT="cleanup-baselines"
[ -n "$TARGET" ] && OUT="cleanup-baselines/$TARGET"

mkdir -p "$OUT"

echo "Writing baselines to $OUT/"

bash scripts/audit/audit-direct-http.sh    > "$OUT/direct-http.csv"
bash scripts/audit/audit-getenv.sh         > "$OUT/getenv.csv"
bash scripts/audit/audit-large-files.sh    > "$OUT/large-files.csv"
bash scripts/audit/audit-print-statements.sh > "$OUT/print-statements.csv"
bash scripts/audit/audit-bare-except.sh    > "$OUT/bare-except.csv"
bash scripts/audit/audit-async-result.sh   > "$OUT/async-result.csv"
bash scripts/audit/audit-inline-fetch.sh   > "$OUT/inline-fetch.csv"
bash scripts/audit/audit-as-any.sh         > "$OUT/as-any.csv"
bash scripts/audit/audit-ctoken.sh         > "$OUT/ctoken.csv"

echo
echo "Baseline summary:"
for f in "$OUT"/*.csv; do
  name=$(basename "$f" .csv)
  # subtract header line
  count=$(($(wc -l < "$f") - 1))
  [ "$count" -lt 0 ] && count=0
  printf "  %-22s %d\n" "$name" "$count"
done
