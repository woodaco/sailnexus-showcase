#!/usr/bin/env bash
# Reports sync-over-async antipatterns in C# code:
#   .Result, .Wait(), GetAwaiter().GetResult()
# outside Migrations/ and Program.cs startup paths.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

PATTERN='\.Result;|\.Wait\(\)|GetAwaiter\(\)\.GetResult'

echo "file,line,match"
grep -rEn --include='*.cs' "$PATTERN" . 2>/dev/null \
  | grep -Ev '/Migrations/|/bin/|/obj/|/node_modules/|/\.git/' \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
