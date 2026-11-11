#!/usr/bin/env bash
# Reports files in scraper_service/ that import direct HTTP clients
# (httpx, aiohttp, requests, urllib.request) outside the canonical
# allowlist defined in
# scraper_service/integrations/anti_bot/check_direct_fetches.py::ALLOWED_PATH_PREFIXES.
#
# CLAUDE.md rule: All SCRAPING-URL fetches must go through
# integrations.anti_bot.fetcher.AntiBotFetcher.fetch(). Non-scraping
# integrations (LLM clients, .NET callbacks, Qdrant/Redis health probes)
# are allowed to use httpx directly — they are listed in the allowlist.
#
# Output: CSV with columns: file,line,match
# Exit 0 always; the consumer compares against baseline.

set -uo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

PATTERN='import\s+(httpx|aiohttp|requests|urllib\.request)|from\s+(httpx|aiohttp|requests|urllib\.request)\s+import'

# Mirrors ALLOWED_PATH_PREFIXES in check_direct_fetches.py. Keep these
# in sync — when adding a non-scraping HTTP integration, add it here AND
# in check_direct_fetches.py (canonical source).
ALLOWED='scraper_service/integrations/anti_bot/'
ALLOWED+='|scraper_service/tests/'
ALLOWED+='|scraper_service/\.venv'
ALLOWED+='|scraper_service/build/'
ALLOWED+='|scraper_service/dist/'
ALLOWED+='|scraper_service/__pycache__/'
ALLOWED+='|scraper_service/transport/'
ALLOWED+='|scraper_service/config/'
ALLOWED+='|scraper_service/tools/'
ALLOWED+='|scraper_service/scripts/'
ALLOWED+='|scraper_service/monitoring/'
ALLOWED+='|scraper_service/validators/'
ALLOWED+='|scraper_service/testing/'
ALLOWED+='|scraper_service/optimization/'
ALLOWED+='|scraper_service/extraction/dom_capture\.py'
ALLOWED+='|scraper_service/adaptive/learning_orchestrator\.py'
ALLOWED+='|scraper_service/adaptive/site_analyzer\.py'
ALLOWED+='|scraper_service/adaptive/url_discovery_service\.py'
ALLOWED+='|scraper_service/api/vision_endpoints\.py'
ALLOWED+='|scraper_service/api/vision_client\.py'
ALLOWED+='|scraper_service/api/n8n_webhooks\.py'
ALLOWED+='|scraper_service/api/fixture_pipeline_api\.py'
ALLOWED+='|scraper_service/api/image_download_api\.py'
ALLOWED+='|scraper_service/api/llm_endpoints\.py'
ALLOWED+='|scraper_service/services/url_pattern_service\.py'
ALLOWED+='|scraper_service/services/image_url_validator\.py'
ALLOWED+='|scraper_service/services/url_exclusion_service\.py'
ALLOWED+='|scraper_service/services/vector_service\.py'
ALLOWED+='|scraper_service/services/vector/'
ALLOWED+='|scraper_service/services/robots_txt_service\.py'
ALLOWED+='|scraper_service/utils/service_health\.py'
ALLOWED+='|scraper_service/setup_services\.py'
ALLOWED+='|scraper_service/integrations/llm_discovery\.py'
ALLOWED+='|scraper_service/integrations/llm_model_utils\.py'
ALLOWED+='|scraper_service/integrations/aspnet_http_client\.py'
ALLOWED+='|scraper_service/integrations/aspnet_client_pkg/'
ALLOWED+='|scraper_service/adaptive/site_analyzer_pkg/'
ALLOWED+='|scraper_service/transport/server_health/'
ALLOWED+='|scraper_service/monitoring/health/'
ALLOWED+='|scraper_service/api/llm/'
ALLOWED+='|scraper_service/api/crawl4ai/'
ALLOWED+='|scraper_service/api/fixtures/'
ALLOWED+='|scraper_service/integrations/config_polling\.py'
ALLOWED+='|scraper_service/integrations/net_callback/'

echo "file,line,match"
grep -rEn --include='*.py' \
  --exclude-dir='venv' --exclude-dir='.venv' --exclude-dir='.venv-ci' \
  --exclude-dir='__pycache__' --exclude-dir='build' --exclude-dir='dist' \
  --exclude-dir='node_modules' \
  "$PATTERN" scraper_service/ 2>/dev/null \
  | grep -Ev "$ALLOWED" \
  | awk -F: '{
      file=$1; line=$2;
      $1=""; $2="";
      sub(/^  /,"");
      gsub(/"/, "\"\"");
      printf "%s,%s,\"%s\"\n", file, line, $0
    }' || true
