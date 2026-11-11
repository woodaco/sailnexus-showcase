#!/usr/bin/env bash
# Reports EF Core / async LINQ calls invoked without a CancellationToken argument.
# These calls swallow cancellation signals and prevent graceful shutdown / request
# abort propagation.
#
# Tracks the canonical EF Core + AspNetCore Identity async surface:
#   ToListAsync, ToArrayAsync, ToDictionaryAsync, ToHashSetAsync, ForEachAsync,
#   FirstAsync, FirstOrDefaultAsync, SingleAsync, SingleOrDefaultAsync,
#   LastAsync, LastOrDefaultAsync, AnyAsync, AllAsync, ContainsAsync,
#   CountAsync, LongCountAsync, SumAsync, AverageAsync, MinAsync, MaxAsync,
#   ElementAtAsync, ElementAtOrDefaultAsync,
#   SaveChangesAsync, LoadAsync, ExecuteUpdateAsync, ExecuteDeleteAsync.
#
# Detects only the zero-arg call form `.Method()` — call sites that already pass
# *any* argument (typically a CancellationToken or a predicate followed by one)
# are assumed compliant.
#
# Excludes Migrations/, bin/, obj/, node_modules/, .git/ and any line tagged
# `noqa: ctoken` for deliberate opt-outs (e.g. fire-and-forget background work
# with its own linked CTS).

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

PATTERN='\.(ToListAsync|ToArrayAsync|ToDictionaryAsync|ToHashSetAsync|ForEachAsync|FirstAsync|FirstOrDefaultAsync|SingleAsync|SingleOrDefaultAsync|LastAsync|LastOrDefaultAsync|AnyAsync|AllAsync|ContainsAsync|CountAsync|LongCountAsync|SumAsync|AverageAsync|MinAsync|MaxAsync|ElementAtAsync|ElementAtOrDefaultAsync|SaveChangesAsync|LoadAsync|ExecuteUpdateAsync|ExecuteDeleteAsync)\(\s*\)'

echo "file,line,match"
grep -rEn --include='*.cs' "$PATTERN" . 2>/dev/null \
  | grep -Ev '/Migrations/|/bin/|/obj/|/node_modules/|/\.git/' \
  | grep -v 'noqa: ctoken' \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
