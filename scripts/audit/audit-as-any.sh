#!/usr/bin/env bash
# Reports TypeScript `as any` and `as unknown as` violations in non-test frontend code.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

[ -d frontend/src ] || { echo "kind,file,line,match"; exit 0; }

echo "kind,file,line,match"

for pattern_pair in 'as-any: as any' 'unknown-cast:as unknown as'; do
  kind="${pattern_pair%%:*}"
  pat="${pattern_pair#*:}"
  grep -rFn "$pat" --include='*.ts' --include='*.svelte' frontend/src 2>/dev/null \
    | grep -Ev '__tests__|tests/|\.test\.|\.spec\.' \
    | awk -F: -v k="$kind" '{
        file=$1; line=$2;
        $1=""; $2="";
        sub(/^  /,"");
        gsub(/"/, "\"\"");
        printf "%s,%s,%s,\"%s\"\n", k, file, line, $0
      }' || true
done
