#!/usr/bin/env bash
# Reports bare print() calls in scraper_service/ outside tools/ and scripts/.
# Logger should be used everywhere else.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

echo "file,line,match"
grep -rEn --include='*.py' \
  --exclude-dir='venv' --exclude-dir='.venv' --exclude-dir='.venv-ci' \
  --exclude-dir='__pycache__' --exclude-dir='build' --exclude-dir='dist' \
  '^\s*print\(' scraper_service/ 2>/dev/null \
  | grep -Ev 'scraper_service/tools/|scraper_service/scripts/|scraper_service/validate_setup\.py|scraper_service/utils/logging_setup\.py|scraper_service/tests/' \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
