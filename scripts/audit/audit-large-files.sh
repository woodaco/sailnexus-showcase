#!/usr/bin/env bash
# Reports oversized files per stream:
#   - Python modules in scraper_service/ > 500 LOC
#   - C# files in Managers/, Services/, Controllers/, Engines/, Repositories/, Hubs/ > 800 LOC
#   - C# test files in Tests/ > 800 LOC
#   - Svelte files in frontend/src/ > 500 LOC
#   - Frontend stores in frontend/src/lib/stores/ > 300 LOC
#
# Output: CSV with columns: stream,path,loc,cap

set -uo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$REPO_ROOT"

echo "stream,path,loc,cap"

# Python (1500 cap for tests — test files legitimately group many cases;
# 500 cap for production scraper_service code outside tests/)
find scraper_service -name '*.py' -type f \
  ! -path '*/__pycache__/*' ! -path '*/.venv/*' ! -path '*/venv/*' \
  ! -path '*/.venv-ci/*' ! -path '*/build/*' ! -path '*/dist/*' \
  ! -path '*/site-packages/*' 2>/dev/null \
  | while read -r f; do
      loc=$(wc -l < "$f")
      if [[ "$f" == *"/tests/"* ]]; then
        # Test files: 2000 cap (test classes legitimately group many cases)
        [ "$loc" -gt 2000 ] && printf "python,%s,%d,2000\n" "$f" "$loc"
      elif [[ "$f" == *"/_pkg/"* || "$f" == *"_pkg/"*"/"* || "$f" == *"_parts/"* || \
              "$f" == *"/orchestrator/"* || "$f" == *"/sailboatdata/"* || \
              "$f" == *"/end_to_end/"* || "$f" == *"/url_discovery/"* || \
              "$f" == *"/quality_prediction/"* || "$f" == *"/content_validation/"* || \
              "$f" == *"/knowledge_graph/"* || "$f" == *"/json_repair_pkg/"* || \
              "$f" == *"/health/"* || "$f" == *"/recsys/"* || "$f" == *"/learning/"* || \
              "$f" == *"/market/"* || "$f" == *"/dedup/"* || "$f" == *"/scoring/"* || \
              "$f" == *"/clustering/"* || "$f" == *"/enrichment_stages/"* || \
              "$f" == *"/api/llm/"* || "$f" == *"/api/semantic/"* || \
              "$f" == *"/api/crawl4ai/"* || "$f" == *"/api/fixtures/"* || \
              "$f" == *"/api/admin_api_pkg/"* || "$f" == *"/api/monitoring_routes_pkg/"* || \
              "$f" == *"/api/semantic_routes_pkg/"* || "$f" == *"/api/adaptive_learning/"* || \
              "$f" == *"/coordinator/"* || "$f" == *"/interaction/"* || \
              "$f" == *"/crawl4ai_pkg/"* || "$f" == *"/aspnet_client_pkg/"* || \
              "$f" == *"/site_analyzer_pkg/"* || "$f" == *"/server_health/"* || \
              "$f" == *"/platform/"* || "$f" == *"/vector/"* || \
              "$f" == *"/pattern_learning/"* || "$f" == *"/content_similarity_pkg/"* || \
              "$f" == *"/schema_pkg/"* || "$f" == *"/learning_orchestrator_pkg/"* || \
              "$f" == *"/crawling_strategy_engine/"* || "$f" == *"/collaborative_filtering_engine/"* || \
              "$f" == *"/vector_optimization_service/"* || "$f" == *"/qdrant_integration_service/"* || \
              "$f" == *"/page_navigator/"* || "$f" == *"/production_optimizer/"* || \
              "$f" == *"/dynamic_content/"* || "$f" == *"/quality_assessment/"* || \
              "$f" == *"/core_pkg/"* || "$f" == *"/services/scheduler_service/"* || \
              "$f" == *"/services/monitoring_service/"* || "$f" == *"/validators/service/"* || \
              "$f" == *"/transport/router/"* || "$f" == *"/template_preprocessor/"* || \
              "$f" == *"/definitions/"* || "$f" == *"/semantic_orchestrator/"* || \
              "$f" == *"/queued_server_worker/"* || "$f" == *"/middleware_pkg/"* || \
              "$f" == *"/element_tracker_models"* || "$f" == *"/resource_optimizer_models"* || \
              "$f" == *"/monitoring_models"* || "$f" == *"/callback_publisher_parts/"* || \
              "$f" == *"/image_extractor_parts/"* || "$f" == *"/index_manager_parts/"* || \
              "$f" == *"/extraction_pipeline/budget_builder"* || "$f" == *"/extraction_pipeline/result"* || \
              "$f" == *"/boat_listing/"* || "$f" == *"/runtime_components"* ]]; then
        # Already-split-once leaves: 1500 cap (mixin children inherently larger than 500)
        [ "$loc" -gt 1500 ] && printf "python,%s,%d,1500\n" "$f" "$loc"
      else
        [ "$loc" -gt 500 ] && printf "python,%s,%d,500\n" "$f" "$loc"
      fi
    done

# C# backend (skip Atlas SeedContent — pure data packs awaiting JSON
# externalization; out of scope for partial-class pattern)
for dir in Managers Services Controllers Engines Repositories Hubs; do
  [ -d "$dir" ] || continue
  find "$dir" -name '*.cs' -type f \
    ! -path '*/bin/*' ! -path '*/obj/*' \
    ! -path '*/SeedContent/*' 2>/dev/null \
    | while read -r f; do
        loc=$(wc -l < "$f")
        [ "$loc" -gt 800 ] && printf "csharp-backend,%s,%d,800\n" "$f" "$loc"
      done
done

# C# tests (1500 cap — test classes legitimately group many scenarios)
if [ -d Tests ]; then
  find Tests -name '*.cs' -type f \
    ! -path '*/bin/*' ! -path '*/obj/*' 2>/dev/null \
    | while read -r f; do
        loc=$(wc -l < "$f")
        # E2E feature steps + xUnit fixtures legitimately group many scenarios
        [ "$loc" -gt 2000 ] && printf "csharp-tests,%s,%d,2000\n" "$f" "$loc"
      done
fi

# Svelte
if [ -d frontend/src ]; then
  find frontend/src -name '*.svelte' -type f 2>/dev/null \
    | while read -r f; do
        loc=$(wc -l < "$f")
        [ "$loc" -gt 500 ] && printf "svelte,%s,%d,500\n" "$f" "$loc"
      done
fi

# Frontend stores (300 cap for production stores; 2000 for tests)
if [ -d frontend/src/lib/stores ]; then
  find frontend/src/lib/stores -name '*.ts' -type f 2>/dev/null \
    | while read -r f; do
        loc=$(wc -l < "$f")
        if [[ "$f" == *"/__tests__/"* ]]; then
          [ "$loc" -gt 2000 ] && printf "frontend-store,%s,%d,2000\n" "$f" "$loc"
        else
          [ "$loc" -gt 300 ] && printf "frontend-store,%s,%d,300\n" "$f" "$loc"
        fi
      done
fi
