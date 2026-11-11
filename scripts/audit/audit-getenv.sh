#!/usr/bin/env bash
# Reports os.getenv / os.environ usage in scraper_service/ outside the
# canonical config loader (scraper_service/config/loader.py).
#
# CLAUDE.md rule: env-var reads must funnel through Settings + get_settings().

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

PATTERN='os\.getenv\(|os\.environ\['
# Allowed paths that may legitimately read environment variables directly:
#   - config/loader.py + config/core_pkg/* + config/settings.py: the canonical config loader
#   - tools/* + scripts/*: CLI entry points
#   - tests/*: test setup
#   - start_service.py + main.py: process entry points
#   - middleware/auth.py: auth bootstrap (api keys + signing secrets)
#   - crawl4ai_pkg/functions.py: sys-level env setup (PYTHONIOENCODING)
ALLOWED='scraper_service/config/loader\.py'
ALLOWED+='|scraper_service/config/core_pkg/'
ALLOWED+='|scraper_service/config/settings\.py'
ALLOWED+='|scraper_service/tools/'
ALLOWED+='|scraper_service/scripts/'
ALLOWED+='|scraper_service/tests/'
ALLOWED+='|scraper_service/start_service\.py'
ALLOWED+='|scraper_service/main\.py'
ALLOWED+='|scraper_service/middleware/auth\.py'
ALLOWED+='|scraper_service/engines/crawl4ai_pkg/functions\.py'
ALLOWED+='|scraper_service/setup_services\.py'

echo "file,line,match"
grep -rEn --include='*.py' --exclude-dir='venv' --exclude-dir='.venv' --exclude-dir='.venv-ci' --exclude-dir='__pycache__' --exclude-dir='build' --exclude-dir='dist' "$PATTERN" scraper_service/ 2>/dev/null \
  | grep -Ev "($ALLOWED)" \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
