#!/usr/bin/env bash
# Reports inline fetch() calls in frontend components, routes, and stores.
# Per cleanup plan, all HTTP must go through lib/services/.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

[ -d frontend/src ] || { echo "file,line,match"; exit 0; }

echo "file,line,match"
grep -rEn --include='*.svelte' --include='*.ts' '\bfetch\(' \
  frontend/src/lib/components frontend/src/routes frontend/src/lib/stores 2>/dev/null \
  | grep -v 'node_modules' \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
