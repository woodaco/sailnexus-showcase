#!/usr/bin/env bash
# Reports bare `except:` in Python (security smell — swallows all errors silently).

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

echo "file,line,match"
grep -rEn --include='*.py' --exclude-dir='venv' --exclude-dir='.venv' --exclude-dir='.venv-ci' --exclude-dir='__pycache__' '^\s*except\s*:' scraper_service/ 2>/dev/null \
  | grep -v 'noqa: bare-except' \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
