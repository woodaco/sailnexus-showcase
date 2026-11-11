#!/usr/bin/env python3
"""
Fixture Extraction Tool - Runs LLM extraction on captured HTML fixtures
and generates seed data JSON for the .NET BoatSeeder.

This tool reads captured HTML fixtures from tests/integration/fixtures/,
runs the full extraction pipeline using a local LLM server, and outputs structured
JSON files that BoatSeeder.cs can consume for realistic seed data.

Usage:
 # Extract all fixtures and generate seed data
 python tools/extract_fixtures.py

 # Extract only marketplace fixtures (skip sailboatdata specs)
 python tools/extract_fixtures.py --marketplace-only

 # Extract only sailboatdata specs
 python tools/extract_fixtures.py --specs-only

 # Dry run - show what would be extracted without running LLM
 python tools/extract_fixtures.py --dry-run

Prerequisites:
 - Fixtures captured: python tools/capture_fixture.py --manifest tools/capture_manifest.json
 - Local LLM server running (see defaults.py DEFAULT_LLM_URL for port)
"""

from transport.http_pool import HttpClientKind, get_client
import argparse
import asyncio
import json
import logging
import os
import sys
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

# Add scraper_service root to path
SCRAPER_ROOT = Path(__file__).parent.parent
sys.path.insert(0, str(SCRAPER_ROOT))

# Load real .env files so we have the actual API key and other secrets
from dotenv import load_dotenv
load_dotenv(SCRAPER_ROOT / ".env")              # scraper_service/.env
load_dotenv(SCRAPER_ROOT.parent / ".env")       # repo root .env (fallback)

# When launched from the fixture pipeline service (auto_run_pipeline / POST /run),
# the parent process sets FIXTURE_EXTRACT_FROM_SERVICE=true and passes real config
# via env vars. In that case, do NOT use test mode — load config from the backend.
# When run standalone (python tools/extract_fixtures.py), use test mode so it can
# start without a .NET backend connection.
from defaults import DEFAULT_BACKEND_URL, DEFAULT_LLM_URL

_FROM_SERVICE = os.environ.get("FIXTURE_EXTRACT_FROM_SERVICE") == "true"
if not _FROM_SERVICE:
    os.environ["PYTHON_TEST_MODE"] = "true"
    if not os.environ.get("ASPNET_BASE_URL"):
        os.environ["ASPNET_BASE_URL"] = DEFAULT_BACKEND_URL

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s [%(levelname)s] %(message)s",
    datefmt="%H:%M:%S",
)
logger = logging.getLogger(__name__)


class BackendUnavailableError(Exception):
    """Raised when the .NET backend is unreachable during extraction.

    Signals callers to stop all extraction work — results can't be stored.
    """
    pass


class TokenBudgetInvalidError(Exception):
    """Raised when the extraction pipeline reports a deterministic token
    budget failure (context_window - response_tokens - overhead - margin <
    MIN_USEFUL_CONTENT_TOKENS).

    The retry loop catches this and fails the fixture IMMEDIATELY without
    the usual 10s/20s backoff cycle — retrying a deterministic budget
    error just burns time. Fix the config and rerun instead.
    """
    pass

# Paths
FIXTURES_DIR = SCRAPER_ROOT / "tests" / "integration" / "fixtures"
# SEED_DATA_DIR: where extracted seed data JSON is written.
# In local dev:../../Data/SeedData (the .NET project's Data dir)
# In Docker: /app/data/seed_data (writable container path, set via env)
_default_seed_dir = str((Path(__file__).parent.parent.parent / "Data" / "SeedData").resolve())
SEED_DATA_DIR = Path(os.environ.get("SEED_DATA_DIR", _default_seed_dir))
# Read from env so Docker/parent process can override
LLM_SERVER_URL = os.environ.get("LLM_SERVER_URL", DEFAULT_LLM_URL)

# Site categories
MARKETPLACE_SITES = {"yachtworld", "boattrader", "sailboatlistings"}
SPEC_SITES = {"sailboatdata"}

# ─── Canonical classification values ───────────────────────────────────
# These MUST match the values used in the frontend filters and C# BoatSeeder.
CANONICAL_KEEL_TYPES = {
    "Fin Keel", "Full Keel", "Wing Keel", "Bulb Keel", "Bilge Keel",
    "Centerboard", "Swing Keel", "Lifting Keel", "Daggerboard", "Shoal Draft",
}
CANONICAL_RIG_TYPES = {"Sloop", "Cutter", "Ketch", "Yawl", "Schooner", "Gaff", "Cat"}
CANONICAL_HULL_MATERIALS = {
    "Fiberglass", "Steel", "Aluminum", "Wood", "Carbon Fiber", "Composite", "Ferro-cement",
}
CANONICAL_HULL_CONFIGS = {"Monohull", "Catamaran", "Trimaran"}
CANONICAL_CONDITIONS = {"New", "Excellent", "Good", "Fair", "Used"}

# Trivial case/abbreviation map — no LLM needed for these.
_TRIVIAL_MAP: dict[str, str] = {
    # ── Hull materials ──
    "fg": "Fiberglass", "grp": "Fiberglass", "frp": "Fiberglass",
    "fiberglass": "Fiberglass", "fibreglass": "Fiberglass",
    "steel": "Steel", "aluminum": "Aluminum", "aluminium": "Aluminum",
    "wood": "Wood", "wooden": "Wood",
    "carbon fiber": "Carbon Fiber", "carbon fibre": "Carbon Fiber",
    "composite": "Composite", "ferro-cement": "Ferro-cement", "ferrocement": "Ferro-cement",
    # ── Conditions ──
    "new": "New", "excellent": "Excellent", "good": "Good", "fair": "Fair", "used": "Used",
    # ── Rig types (including common subtypes) ──
    "sloop": "Sloop", "cutter": "Cutter", "ketch": "Ketch",
    "yawl": "Yawl", "schooner": "Schooner", "gaff": "Gaff", "cat": "Cat",
    "fractional sloop": "Sloop", "masthead sloop": "Sloop", "fractional": "Sloop",
    "frac. sloop (rotating spar)": "Sloop", "bermuda sloop": "Sloop",
    "masthead ketch": "Ketch", "staysail ketch": "Ketch",
    "masthead yawl": "Yawl",
    "staysail cutter": "Cutter", "gaff cutter": "Gaff",
    "cat rig": "Cat", "cat boat": "Cat",
    # ── Keel types (including common compound descriptions) ──
    "fin keel": "Fin Keel", "full keel": "Full Keel", "wing keel": "Wing Keel",
    "bulb keel": "Bulb Keel", "bilge keel": "Bilge Keel",
    "centerboard": "Centerboard", "swing keel": "Swing Keel",
    "lifting keel": "Lifting Keel", "daggerboard": "Daggerboard",
    "shoal draft": "Shoal Draft",
    "fin": "Fin Keel", "full": "Full Keel", "wing": "Wing Keel",
    "bulb": "Bulb Keel", "deep": "Fin Keel",
    "long keel": "Full Keel", "modified full keel": "Full Keel",
    "twin keel": "Bilge Keel", "lead keel": "Fin Keel",
    "lead racing keel": "Fin Keel", "lead-hung keel": "Fin Keel",
    "fin keel with bulb": "Bulb Keel", "fin keel with integral bulb": "Bulb Keel",
    "t-bulb keel with strut": "Bulb Keel",
    "fin keel with centerboard": "Centerboard",
    "shoal keel with center board": "Centerboard",
    "molded keel with dual centerboards": "Centerboard",
    "ballast keel": "Fin Keel", "skeg": "Fin Keel",
    # ── Hull configs ──
    "monohull": "Monohull", "catamaran": "Catamaran", "trimaran": "Trimaran",
    "multihull": "Catamaran", "sail": "Monohull", "motorsailer": "Monohull",
}


async def reclassify_non_canonical_fields(
    listings: List[Dict[str, Any]],
    models: List[Dict[str, Any]],
    llm_url: str,
) -> Tuple[List[Dict[str, Any]], List[Dict[str, Any]]]:
    """Scan all classification fields and reclassify non-canonical values.

    Pass 1: trivial case / abbreviation normalization (instant, no LLM).
    Pass 2: batch all remaining unknowns into ONE LLM call for semantic
    classification.
    Pass 3: strict validation — anything the LLM returns that isn't in the
    canonical set gets nulled.
    """
    listing_fields: Dict[str, set] = {
        "keelType": CANONICAL_KEEL_TYPES,
        "rigType": CANONICAL_RIG_TYPES,
        "hullMaterial": CANONICAL_HULL_MATERIALS,
        "hullConfiguration": CANONICAL_HULL_CONFIGS,
        "condition": CANONICAL_CONDITIONS,
    }
    model_fields: Dict[str, set] = {
        "keelType": CANONICAL_KEEL_TYPES,
        "rigType": CANONICAL_RIG_TYPES,
        "hullMaterial": CANONICAL_HULL_MATERIALS,
        "hullType": CANONICAL_HULL_CONFIGS,
    }

    # Collect non-canonical values
    tasks: List[Tuple[dict, str, str, set]] = []  # (record, field, raw, canonical_set)
    for record in listings:
        for field, canonical_set in listing_fields.items():
            val = record.get(field)
            if val and val not in canonical_set:
                tasks.append((record, field, val, canonical_set))
    for record in models:
        for field, canonical_set in model_fields.items():
            val = record.get(field)
            if val and val not in canonical_set:
                tasks.append((record, field, val, canonical_set))

    if not tasks:
        logger.info("All classification fields already canonical — no reclassification needed")
        return listings, models

    # Pass 1: trivial normalization
    remaining: List[Tuple[dict, str, str, set]] = []
    trivial_fixed = 0
    for record, field, val, canonical_set in tasks:
        mapped = _TRIVIAL_MAP.get(val.strip().lower())
        if mapped and mapped in canonical_set:
            record[field] = mapped
            trivial_fixed += 1
        else:
            remaining.append((record, field, val, canonical_set))

    logger.info(
        f"Classification normalization: {trivial_fixed} fixed by trivial map, "
        f"{len(remaining)} need LLM classification"
    )

    if not remaining:
        return listings, models

    # Pass 2: LLM classification — one item at a time for reliability
    llm_model = os.environ.get("LLM_MODEL", "")
    if not llm_model:
        try:
            from config import get_config
            cfg = get_config().llm
            llm_model = cfg.model if cfg else ""
        except Exception:
            llm_model = ""

    applied = 0
    nulled = 0
    errors = 0

    client = get_client(HttpClientKind.Tool)
    for record, field, val, canonical_set in remaining:
        options = ", ".join(sorted(canonical_set))
        prompt = (
            f'Classify "{val}" into exactly one of: {options}.\n'
            f"Reply with ONLY the category name, nothing else. "
            f"If none fit, reply with the word null."
        )
        try:
            resp = await client.post(
                f"{llm_url}/v1/chat/completions",
                json={
                    "model": llm_model,
                    "messages": [{"role": "user", "content": prompt}],
                    "temperature": 0.0,
                    "max_tokens": 20,
                    "chat_template_kwargs": {"enable_thinking": False},
                }, timeout=60)
            resp.raise_for_status()
            result = resp.json()
            message = result["choices"][0]["message"]
            text = (message.get("content") or "").strip()
            # Strip quotes if model wrapped the answer
            text = text.strip('"').strip("'").strip()

            if text in canonical_set:
                record[field] = text
                applied += 1
            else:
                record[field] = None
                nulled += 1
        except Exception as exc:
            logger.debug(f"LLM classify failed for '{val}': {exc}")
            record[field] = None
            errors += 1
    logger.info(
        f"LLM classification: {applied} classified, {nulled} nulled, {errors} errors"
    )

    return listings, models


_last_route_refresh = 0.0
_ROUTE_REFRESH_INTERVAL = 30  # Refresh routes every 30 seconds


async def _refresh_routes_if_needed():
    """Refresh model-type routes from the backend so mid-run config changes apply.

    Called periodically during extraction so that changes made in the admin UI
    (e.g. switching the model on a server) take effect without restarting.
    """
    global _last_route_refresh
    now = time.time()
    if now - _last_route_refresh < _ROUTE_REFRESH_INTERVAL:
        return
    _last_route_refresh = now

    if not _FROM_SERVICE:
        return  # Standalone mode has no backend to refresh from

    try:
        from config import get_config
        from integrations.aspnet_http_client import AspNetHttpClient

        llm_config = get_config().llm
        client = AspNetHttpClient()
        new_routes = await client.get_model_type_routes()
        if new_routes and new_routes != llm_config.model_type_routes:
            old_count = len(llm_config.model_type_routes) if llm_config.model_type_routes else 0
            llm_config.replace_routes(new_routes)
            logger.info(
                f"Refreshed model-type routes from backend: "
                f"{old_count} -> {len(new_routes)} entries"
            )
    except Exception as e:
        logger.debug(f"Route refresh skipped: {e}")


def _init_config_providers():
    """Initialize the shared ConfigLoader for LLM extraction.

    Phase 1 refactor note: this function used to call
    ``init_standalone_config()`` which chained through 11 individual config
    providers. Those providers have been replaced by a single
    :class:`ConfigLoader`. We simply set the env vars the loader needs and
    hand off to :func:`_init_async_config_providers`.
    """
    if _FROM_SERVICE:
        # Running as a subprocess launched by the Python service itself.
        # The parent has already populated ASPNET_BASE_URL and API key envs,
        # so the ConfigLoader in _init_async_config_providers will fetch the
        # full bootstrap payload from the live backend.
        logger.info("Running from service — ConfigLoader will fetch bootstrap from live backend")
        return

    # Standalone mode: fall back to test-mode fixtures. Override the LLM URL
    # below in _apply_real_llm_config() after the snapshot is loaded.
    os.environ["PYTHON_TEST_MODE"] = "true"
    logger.info("Standalone mode — ConfigLoader will build snapshot from test fixtures")


async def _init_async_config_providers():
    """Load the shared ConfigLoader snapshot, then override LLM settings.

    When from-service: the loader fetches the full bootstrap payload from the
    .NET backend via the normal production path.
    When standalone: the loader builds an in-memory snapshot from
    :func:`build_test_mode_payload`, then :func:`_apply_real_llm_config`
    overrides the LLM section with values from env vars or auto-discovery.
    """
    from config import get_config_loader

    loader = get_config_loader()
    try:
        await loader.startup_load(max_retries=5)
    except Exception as e:
        logger.warning(
            f"Could not load ConfigLoader from backend: {e}. "
            f"Falling back to test-mode fixtures."
        )
        os.environ["PYTHON_TEST_MODE"] = "true"
        loader._test_mode = True
        await loader.startup_load()
        if _FROM_SERVICE:
            os.environ.pop("PYTHON_TEST_MODE", None)

    # Apply env var overrides for LLM config. Standalone mode especially
    # needs this — without it the test-mode fixtures have is_enabled=False
    # and model_name="gpt-oss-20b-Q4_K_M" regardless of what's actually
    # running locally.
    _apply_real_llm_config()
    _validate_llm_config()


def _apply_real_llm_config():
    """Override the loaded LLM snapshot with a real local LLM model.

    The new ConfigLoader holds an immutable Pydantic snapshot, so every
    override is collected into a single dict and applied in one
    ``model_copy(update=...)`` call at the end. The resulting snapshot is
    stored back on the loader singleton.

    Env var resolution order for the model name:

    1. ``LLM_MODEL_NAME`` env var (set by the parent process / fixture pipeline)
    2. The model already in the snapshot (from backend in from-service mode)

    Standalone fixture extraction cannot auto-discover from ``/v1/models``
    anymore — that helper lived in the deleted ``standalone_config`` module.
    Set ``LLM_MODEL_NAME`` explicitly in standalone mode.
    """
    import json as _json
    from config import get_config_loader

    loader = get_config_loader()
    if loader._snapshot is None:
        logger.error("ConfigLoader snapshot is None — startup_load() was not called")
        return

    snapshot = loader._snapshot
    current_llm = snapshot.llm
    model_name = os.environ.get("LLM_MODEL_NAME") or current_llm.model_name
    if not model_name or model_name == "test-model":
        logger.warning(
            "Could not determine local LLM model name. "
            "Set LLM_MODEL_NAME or run from-service so the backend supplies it."
        )
        return

    logger.info(f"Applying real LLM config: model={model_name}, url={LLM_SERVER_URL}")

    # ── Single override dict that we'll apply via model_copy at the end ──
    llm_overrides: dict = {
        "model_name": model_name,
        "is_enabled": True,
        "llm_url": LLM_SERVER_URL,
    }

    def _coerce(env_key: str, field_name: str, parser, log_label: str | None = None):
        raw = os.environ.get(env_key)
        if raw is None:
            return
        try:
            llm_overrides[field_name] = parser(raw)
            if log_label:
                logger.info(f"  {log_label}: {llm_overrides[field_name]}")
        except (ValueError, TypeError):
            logger.warning(f"Ignoring invalid {env_key}={raw!r}")

    _coerce("LLM_CONTEXT_WINDOW", "context_window_size", int)
    _coerce("LLM_TEMPERATURE", "temperature", float)
    _coerce("LLM_TOP_K", "top_k", int)
    _coerce("LLM_TOP_P", "top_p", float)
    _coerce("LLM_TIMEOUT_SECONDS", "timeout_seconds", int, log_label="Timeout (seconds)")
    _coerce("LLM_DATA_EXTRACTION_TIMEOUT", "data_extraction_timeout_seconds", int,
            log_label="Data extraction timeout (seconds)")
    _coerce("LLM_SAILBOATDATA_TIMEOUT", "sailboat_data_extraction_timeout_seconds", int,
            log_label="SailboatData extraction timeout (seconds)")

    # LLM_MAX_TOKENS is special: both max_tokens and num_predict sync to it
    # because llama-server / Ollama use num_predict as the response budget and
    # OpenAI-compatible servers use max_tokens. Keeping them in sync avoids
    # divergence downstream.
    max_tokens_raw = os.environ.get("LLM_MAX_TOKENS")
    if max_tokens_raw is not None:
        try:
            mt = int(max_tokens_raw)
            llm_overrides["max_tokens"] = mt
            llm_overrides["num_predict"] = mt
        except ValueError:
            logger.warning(f"Ignoring invalid LLM_MAX_TOKENS={max_tokens_raw!r}")

    # Context window guard: if the current snapshot has a bad value and we
    # weren't given an override, pick a safe default. max_content_tokens is
    # always left null so TokenBudget.derive() computes it at runtime — the
    # old `* 0.7` / `* 0.8` multipliers are gone for good.
    effective_ctx = llm_overrides.get("context_window_size", current_llm.context_window_size)
    if effective_ctx <= 0:
        llm_overrides["context_window_size"] = 32768
    llm_overrides["max_content_tokens"] = None

    # Timeout guard: same principle — if the env didn't provide one and the
    # current value is invalid, fall back to a 15-minute default.
    effective_timeout = llm_overrides.get("timeout_seconds", current_llm.timeout_seconds)
    if effective_timeout <= 0:
        llm_overrides["timeout_seconds"] = 900
        logger.info("  Timeout: 900s (default - no production config available)")

    # Load server type mapping from parent process (Ollama vs OpenAI-compatible)
    server_types_map: dict[str, str] = {}
    server_types_json = os.environ.get("LLM_SERVER_TYPES", "")
    if server_types_json:
        try:
            server_types_map = _json.loads(server_types_json)
            logger.info(f"  Server types: {server_types_map}")
        except (json.JSONDecodeError, TypeError) as e:
            logger.warning(f"  Failed to parse LLM_SERVER_TYPES: {e}")

    # Servers list: prefer the LLM_SERVER_URLS env var (from parent process)
    # over whatever's already in the snapshot. If neither is set, synthesize
    # a single-entry list for the local LLM server so downstream code has a
    # valid URL to talk to.
    server_urls_str = os.environ.get("LLM_SERVER_URLS", "")
    if server_urls_str:
        server_urls = [u.strip() for u in server_urls_str.split(",") if u.strip()]
        llm_overrides["servers"] = [
            {
                "url": url,
                "name": f"Server-{i+1}",
                "is_enabled": True,
                "status": "healthy",
                "serverType": server_types_map.get(url.rstrip("/"), "OpenAICompatible"),
            }
            for i, url in enumerate(server_urls)
        ]
        if server_urls:
            llm_overrides["llm_url"] = server_urls[0]
        logger.info(f"  Servers: {server_urls}")
    elif not current_llm.servers:
        # Standalone mode: populate with local LLM server entry
        llm_overrides["servers"] = [
            {
                "url": LLM_SERVER_URL,
                "name": "Local-LLM",
                "is_enabled": True,
                "status": "healthy",
                "serverType": server_types_map.get(LLM_SERVER_URL.rstrip("/"), "OpenAICompatible"),
            }
        ]
        logger.info(f"  Server: {LLM_SERVER_URL} (auto-configured)")

    # Model type routes: prefer whatever's already in the snapshot (loaded
    # from the backend, authoritative) over the env var (may be stale if the
    # user changed config between parent startup and subprocess launch). The
    # env var is only used if the snapshot has nothing.
    if not current_llm.model_type_routes:
        routes_json = os.environ.get("LLM_MODEL_TYPE_ROUTES")
        if routes_json:
            try:
                parsed_routes = _json.loads(routes_json)
                llm_overrides["model_type_routes"] = parsed_routes
                logger.info(
                    f"  Model type routes: {len(parsed_routes)} entries (from parent env)"
                )
            except (json.JSONDecodeError, TypeError) as e:
                logger.warning(f"  Failed to parse LLM_MODEL_TYPE_ROUTES: {e}")
    else:
        logger.info(
            f"  Model type routes: {len(current_llm.model_type_routes)} entries (from backend API)"
        )

    # ── Single atomic update ──
    new_llm = current_llm.model_copy(update=llm_overrides)
    loader._snapshot = snapshot.model_copy(update={"llm": new_llm})


def _validate_llm_config():
    """Validate that the loaded LLM snapshot is usable for extraction.

    Reads from the shared ConfigLoader snapshot and aborts if the LLM is
    not runnable (empty model, no URL, or still on test-mode defaults).
    """
    from config import get_config_loader

    loader = get_config_loader()
    if loader._snapshot is None:
        logger.error("ConfigLoader snapshot is None after initialization - cannot extract")
        sys.exit(1)

    llm = loader._snapshot.llm
    logger.info(
        f"Effective LLM config: model={llm.model_name}, "
        f"url={llm.llm_url}, enabled={llm.is_enabled}, "
        f"servers={len(llm.servers)}, "
        f"context_window={llm.context_window_size}, "
        f"top_k={llm.top_k}, top_p={llm.top_p}, "
        f"timeout={llm.timeout_seconds}s"
    )

    if not llm.model_name:
        logger.error("LLM model name is empty - cannot extract")
        sys.exit(1)

    if llm.model_name == "test-model":
        logger.error(
            "LLM model is still 'test-model' after config override. "
            "Set LLM_MODEL_NAME env var or run with ASPNET_BASE_URL pointing at a backend."
        )
        sys.exit(1)

    if not llm.llm_url and not llm.servers:
        logger.error("No LLM server URLs configured - cannot extract")
        sys.exit(1)


async def _test_llm_connectivity(request_logger=None) -> bool:
    """Test LLM connectivity via the DB-driven ExtractionPipeline.

    The old path constructed an ``LLMProcessor`` (deleted in Phase 2e)
    and called ``comprehensive_analysis`` against a tiny crawl result.
    The new path uses :func:`dependency_injection.get_extraction_pipeline`
    so the check runs through the same load-balanced LlmClient, the
    same DB-backed template + truncation policy, and the same JSON
    validator as production extractions.
    """
    from dependency_injection import get_extraction_pipeline

    logger.info("Testing LLM connectivity through production pipeline (with queueing)...")
    try:
        pipeline = get_extraction_pipeline()
        if pipeline is None:
            logger.error(
                "LLM connectivity test failed: ExtractionPipeline unavailable. "
                "Ensure the LlmClient singleton is initialized before running "
                "this tool."
            )
            return False
        result = await pipeline.extract(
            content="<p>Boat name: Test Vessel. Year: 2020. Price: $10000.</p>",
            url="https://test.example.com/connectivity-check",
            template_key="boat_listing",
        )
        if result.success and result.extracted_data:
            logger.info(
                f"LLM connectivity test passed via production pipeline: "
                f"quality={result.quality_score:.2f}"
            )
            return True
        logger.error(
            f"LLM connectivity test failed: extraction returned success={result.success}, "
            f"data={'present' if result.extracted_data else 'None'}, "
            f"error={result.error!r}. "
            f"The LLM server could not extract data from a trivial test input."
        )
        return False
    except Exception as e:
        logger.error(f"LLM connectivity test failed through production pipeline: {e}")
        return False


def check_llm_server_health() -> bool:
    """Check if the local LLM server is running with models available."""
    import httpx
    try:
        response = httpx.get(
            f"{LLM_SERVER_URL}/v1/models",
            timeout=httpx.Timeout(connect=5.0, read=5.0, write=5.0, pool=5.0),
        )
        if response.status_code == 200:
            data = response.json()
            models = data.get("data", [])
            if models:
                logger.info(f"LLM server has {len(models)} model(s): {[m.get('id') for m in models[:3]]}")
                return True
            else:
                logger.error("LLM server is running but has no models loaded. Load a model in your LLM server.")
    except Exception as e:
        logger.error(f"LLM server health check failed: {e}")
    return False



# Fixture discovery and loading — delegated to shared fixture_helpers module
from tests.integration.fixture_helpers import discover_fixtures, load_fixture

# Validation helpers (ground truth + JSON-LD) — moved to fixture_validator.py
from tools.fixture_validator import (
    MARKETPLACE_FIELD_CHECKS,
    MARKETPLACE_CRITICAL_FIELDS,
    SPEC_FIELD_CHECKS,
    SPEC_CRITICAL_FIELDS,
    _load_ground_truth,
    _compare_to_ground_truth,
    _extract_json_ld_price,
    _extract_json_ld_description,
)

# Serialization helpers — moved to fixture_serializer.py
from tools.fixture_serializer import (
    _normalize_listing_for_seed,
    _normalize_spec_for_seed,
    _sanitize_listings_for_seed,
    print_extraction_report,
    _save_incremental_progress,
    _load_incremental_progress,
    _normalize_url_for_match,
    _snake_to_camel_keys,
)


async def _report_pipeline_capture(
    url: str,
    success: bool,
    quality_score: float,
    duration_ms: float,
    extracted_data: Optional[Dict[str, Any]],
    error_message: Optional[str],
    steps: List[Dict[str, Any]],
    raw_html: Optional[str] = None,
    page_title: Optional[str] = None,
) -> None:
    """Report an extraction to the Extraction Pipeline capture system.

    This populates the admin dashboard's Extraction Pipeline page with capture
    records, giving full visibility into fixture extraction performance.

    When raw_html is provided, also reports a DOM capture for visual replay
    in the dashboard (highlighting extracted fields in the original page).
    """
    try:
        from integrations.callback_publisher import get_callback_publisher
        client = get_callback_publisher()
        if not client:
            return

        quality_level = "FAILED"
        if success:
            if quality_score >= 0.8:
                quality_level = "EXCELLENT"
            elif quality_score >= 0.6:
                quality_level = "GOOD"
            elif quality_score >= 0.4:
                quality_level = "ACCEPTABLE"
            else:
                quality_level = "POOR"

        capture_payload = {
            "scraper_run_id": None,
            "scraper_configuration_id": None,
            "source_url": url,
            "extraction_success": success,
            "final_stage": "final_output" if success else (
                next((s["stage_name"] for s in reversed(steps) if not s.get("success", True)), "unknown")
            ),
            "total_duration_ms": duration_ms,
            "overall_error": error_message,
            "quality_score": quality_score,
            "quality_level": quality_level,
            "extracted_data": extracted_data,
            "steps": steps,
            "applied_learning_rules": [],
        }

        capture_id = await client.report_pipeline_capture(capture_payload, queue_on_failure=False)
        if capture_id:
            logger.info(f"    Pipeline capture reported: ID={capture_id}")
        else:
            logger.debug("    Pipeline capture report returned no ID (backend may be unavailable)")

        # Report DOM capture for visual replay in the dashboard.
        # On retry attempts, the same URL may already have a DOM capture from a
        # previous failed attempt. HTTP 500 from the backend is expected in this
        # case (duplicate constraint) and is handled gracefully.
        if capture_id and raw_html:
            try:
                from extraction.dom_capture import capture_html_state
                dom_cap = await capture_html_state(
                    html=raw_html,
                    extraction_capture_id=capture_id,
                    page_title=page_title,
                    source_url=url,
                )
                # Track extracted fields in the DOM for element highlighting
                if extracted_data:
                    dom_cap.track_extraction(extracted_data, "llm_execution", 3)
                dom_payload = dom_cap.to_api_payload()
                # to_api_payload omits source_url today; the .NET stream
                # consumer needs it to look up the parent pipeline-capture
                # row when capture_id is just a Redis stream id.
                dom_payload.setdefault("source_url", url)
                dom_payload.setdefault("url", url)
                dom_id = await client.report_dom_capture(dom_payload, queue_on_failure=False)
                if dom_id:
                    logger.info(f"    DOM capture reported: ID={dom_id}")
            except Exception as e:
                err_str = str(e)
                if "500" in err_str or "duplicate" in err_str.lower() or "conflict" in err_str.lower():
                    logger.debug(f"    DOM capture skipped (likely duplicate from retry): {e}")
                else:
                    logger.warning(f"    Could not report DOM capture: {e}")
    except Exception as e:
        logger.debug(f"    Could not report pipeline capture (non-fatal): {e}")


def _reduce_oversized_markdown(markdown: str, max_chars: int = 50000,
                               preserve_first_n: int = 20) -> str:
    """Reduce oversized markdown content to fit within LLM context limits.

    YachtWorld pages are 1.3-1.5 MB raw HTML. Even after template preprocessing
    and markdown conversion, they can be 110-141K chars. This function applies
    aggressive deduplication and stripping to get content under max_chars.

    Args:
        markdown: Raw markdown content to reduce.
        max_chars: Target maximum character count.
        preserve_first_n: Number of leading lines to preserve unconditionally.
            The header area typically contains the listing's own price and
            key metadata. Default 20.

    Applied when markdown exceeds max_chars. Operations (in order):
        1. Strip lines >2000 chars (inline JSON data blobs, base64 images)
        2. Deduplicate repeated lines
        3. Remove clusters of similar listing cards (price-pattern detection)
        4. Collapse excessive whitespace
    """
    if len(markdown) <= max_chars:
        return markdown

    original_len = len(markdown)
    lines = markdown.split("\n")

    # Step 1: Strip excessively long lines (JSON data blobs, inline SVGs, etc.)
    lines = [line for line in lines if len(line) <= 2000]

    # Step 2: Deduplicate repeated lines (YachtWorld repeats listing cards)
    seen = set()
    deduped_lines = []
    for line in lines:
        stripped = line.strip()
        if not stripped:
            # Keep a single blank line between content
            if deduped_lines and deduped_lines[-1].strip() == "":
                continue
            deduped_lines.append(line)
        elif stripped not in seen:
            seen.add(stripped)
            deduped_lines.append(line)
    lines = deduped_lines

    # Step 3: Remove clusters of similar listing cards
    # YachtWorld search results have repeating price patterns like "$29,900" or "€45,000"
    # Preserve the first N lines unconditionally (header area with the listing's own price)
    import re
    price_pattern = re.compile(r'[\$€£]\s*[\d,]+(?:\.\d{2})?')
    price_line_count = 0
    max_price_lines = 15  # Keep at most 15 price-containing lines (enough context)
    filtered_lines = []
    for i, line in enumerate(lines):
        if i < preserve_first_n:
            filtered_lines.append(line)
            continue
        if price_pattern.search(line):
            price_line_count += 1
            if price_line_count <= max_price_lines:
                filtered_lines.append(line)
        # else: skip this duplicate listing card line
        else:
            filtered_lines.append(line)
    lines = filtered_lines

    # Step 4: Collapse excessive whitespace (3+ blank lines → 1)
    result_lines = []
    blank_count = 0
    for line in lines:
        if not line.strip():
            blank_count += 1
            if blank_count <= 1:
                result_lines.append(line)
        else:
            blank_count = 0
            result_lines.append(line)

    result = "\n".join(result_lines)
    logger.info(
        f"    Reduced oversized markdown: {original_len:,} → {len(result):,} chars "
        f"({(1 - len(result) / original_len) * 100:.0f}% reduction)"
    )
    return result


async def extract_marketplace_listing(
    site: str, name: str, html: str, url: str,
    request_logger=None,
) -> Optional[Dict[str, Any]]:
    """Extract a boat listing from marketplace HTML using LLM.

    Uses the same production pipeline as live scraping:
    - preprocess_html_with_template for HTML cleanup
    - ExtractionPipeline.extract for LLM extraction (with load balancer)
    - BoatListing Pydantic validation for data quality checks
    - LlmRequestLogger for audit logging to the .NET backend
    - Pipeline capture reporting for admin dashboard visibility
    """
    from extraction.template_preprocessor import preprocess_html_with_template, html_to_markdown
    from dependency_injection import get_extraction_pipeline
    from schemas.boat_listing_schema import BoatListing
    from config import get_config
    _llm_config = get_config().llm

    logger.info(f"  Extracting marketplace listing: {site}/{name}")
    pipeline_start = time.time()
    steps: List[Dict[str, Any]] = []
    now_iso = datetime.now(timezone.utc).isoformat()

    # Force-expand collapsed/hidden content before any processing.
    # Safety net for fixtures captured before the Crawl4AI JS expansion overhaul
    # or where JS expansion missed something (e.g., <details> elements, display:none).
    from utils.html_expander import expand_all_content
    html, expansion_count = expand_all_content(html)
    if expansion_count > 0:
        logger.info(f"    Pre-extraction HTML expansion: {expansion_count} elements expanded")

    # Extract JSON-LD ground-truth fields from raw HTML BEFORE preprocessing strips the
    # <script> tags that contain them. JSON-LD Product schema is the authoritative source
    # for price AND description on marketplace sites (BoatTrader, YachtWorld, Boats.com).
    json_ld_price = _extract_json_ld_price(html, url)
    if json_ld_price is not None:
        logger.info(f"    JSON-LD ground-truth price: ${json_ld_price:,.0f}")

    json_ld_description = _extract_json_ld_description(html, url)
    if json_ld_description:
        logger.info(
            f"    JSON-LD ground-truth description: {len(json_ld_description)} chars "
            f"(preview: {json_ld_description[:80]!r})"
        )

    # Step 1: Preprocess
    preprocess_start = time.time()
    cleaned_html, images, reduction_pct, template = preprocess_html_with_template(html, url)
    preprocess_ms = (time.time() - preprocess_start) * 1000
    logger.info(f"    Preprocessed: {len(html):,} -> {len(cleaned_html):,} ({reduction_pct:.0f}% reduction)")
    steps.append({
        "step_number": 1,
        "stage_name": "content_cleaning",
        "timestamp": now_iso,
        "duration_ms": preprocess_ms,
        "success": True,
        "metadata": {
            "original_size": len(html),
            "cleaned_size": len(cleaned_html),
            "reduction_pct": round(reduction_pct, 1),
            "template_used": template.__class__.__name__ if template else None,
            "images_found": len(images),
        },
    })

    # Step 2: Convert preprocessed HTML to markdown (same pattern as live scraping)
    markdown_start = time.time()
    markdown = html_to_markdown(cleaned_html)
    markdown_ms = (time.time() - markdown_start) * 1000
    logger.info(f"    Markdown conversion: {len(cleaned_html):,} HTML → {len(markdown):,} markdown")
    steps.append({
        "step_number": 2,
        "stage_name": "markdown_conversion",
        "timestamp": now_iso,
        "duration_ms": markdown_ms,
        "success": True,
        "metadata": {
            "html_size": len(cleaned_html),
            "markdown_size": len(markdown),
            "reduction_pct": round((1 - len(markdown) / len(cleaned_html)) * 100, 1) if cleaned_html else 0,
        },
    })

    # Step 3: LLM extraction via the DB-driven ExtractionPipeline.
    # Content sizing, schema text, prompt template, and quality scoring
    # are all resolved from the ``boat_listing`` template at runtime.
    pipeline = get_extraction_pipeline()
    if pipeline is None:
        raise RuntimeError(
            "ExtractionPipeline unavailable — fixture tool cannot extract "
            "without the LlmClient singleton initialized."
        )

    llm_start = time.time()
    try:
        result = await pipeline.extract(
            content=markdown,
            url=url,
            template_key="boat_listing",
        )
    except Exception as e:
        llm_ms = (time.time() - llm_start) * 1000
        logger.error(f"    LLM extraction failed: {e}")
        steps.append({
            "step_number": 3,
            "stage_name": "llm_execution",
            "timestamp": now_iso,
            "duration_ms": llm_ms,
            "success": False,
            "error": str(e),
            "llm_model": _llm_config.model_name if _llm_config else None,
        })
        total_ms = (time.time() - pipeline_start) * 1000
        await _report_pipeline_capture(
            url=url, success=False, quality_score=0.0,
            duration_ms=total_ms, extracted_data=None,
            error_message=str(e), steps=steps,
            raw_html=html, page_title=f"{site}/{name}",
        )
        return None

    llm_ms = (time.time() - llm_start) * 1000

    # Fail-fast on deterministic budget errors. Retrying burns ~30s per
    # fixture on a failure that will recur every attempt.
    if result.error and result.error.startswith("token_budget_invalid"):
        raise TokenBudgetInvalidError(result.error)

    if not result.success or not result.extracted_data:
        # Surface the richest error signal available. Priority order:
        # 1. result.error — transport-level cause ("HTTP 500: Model loading",
        # "Request timeout: timeout after 120s", "token_budget_invalid:...")
        # 2. validation_errors — Pydantic / schema failures post-LLM
        # 3. "No data extracted" — last-resort sentinel
        # Before this fix the UI's "Pipeline Error" column always showed
        # a bare "No data" because result.error was ignored, making it
        # impossible to tell whether the call timed out, the model 500'd,
        # or the response just didn't validate.
        error_detail = (
            result.error
            or ("; ".join(result.validation_errors) if result.validation_errors else None)
            or "No data extracted"
        )
        logger.warning(f"    Extraction failed: {error_detail}")
        steps.append({
            "step_number": 3,
            "stage_name": "llm_execution",
            "timestamp": now_iso,
            "duration_ms": llm_ms,
            "success": False,
            "error": error_detail,
            "llm_model": _llm_config.model_name if _llm_config else None,
        })
        total_ms = (time.time() - pipeline_start) * 1000
        await _report_pipeline_capture(
            url=url, success=False, quality_score=0.0,
            duration_ms=total_ms, extracted_data=None,
            error_message=error_detail,
            steps=steps,
            raw_html=html, page_title=f"{site}/{name}",
        )
        return None

    data = result.extracted_data
    field_count = len([v for v in data.values() if v is not None]) if data else 0
    steps.append({
        "step_number": 3,
        "stage_name": "llm_execution",
        "timestamp": now_iso,
        "duration_ms": llm_ms,
        "success": True,
        "llm_model": _llm_config.model_name if _llm_config else None,
        "token_count": result.tokens_used,
        "field_count": field_count,
        "completeness_score": result.quality_score,
        "content_accuracy_score": result.quality_score,
        "metadata": {
            "quality_score": result.quality_score,
            "completeness_score": result.quality_score,
        },
    })

    # Step 4: Validate extracted data through the same Pydantic model used in production.
    # This catches bogus prices, out-of-range years, invalid dimensions, etc.
    validation_start = time.time()
    validation_errors: List[str] = []
    validation_warnings: List[str] = []
    try:
        validated = BoatListing(**data)
        # Merge validated (cleaned) values back - validators may have fixed formatting
        validated_dict = validated.model_dump(exclude_none=True)
        data.update(validated_dict)
        logger.info(f"    Pydantic validation passed: {validated.title[:50]}")
    except Exception as e:
        logger.warning(f"    Pydantic validation issues (using raw data): {e}")
        validation_warnings.append(str(e))

    validation_ms = (time.time() - validation_start) * 1000

    # Override LLM price with JSON-LD price when available and significantly different
    if json_ld_price is not None:
        llm_price = data.get("price")
        # Coerce to float - LLM sometimes returns price as a string like "29900"
        try:
            llm_price = float(llm_price) if llm_price is not None else None
            data["price"] = llm_price  # store the coerced value back
        except (ValueError, TypeError):
            llm_price = None
        if llm_price is None or llm_price == 0:
            logger.info(f"    JSON-LD price override: LLM returned {llm_price}, using ${json_ld_price:,.0f}")
            data["price"] = json_ld_price
            validation_warnings.append(f"JSON-LD price override: LLM returned {llm_price}")
        elif llm_price > 0:
            price_diff_pct = abs(llm_price - json_ld_price) / json_ld_price * 100
            if price_diff_pct > 20:
                logger.warning(
                    f"    JSON-LD price override: LLM=${llm_price:,.0f} vs JSON-LD=${json_ld_price:,.0f} "
                    f"({price_diff_pct:.0f}% diff) - using JSON-LD price"
                )
                data["price"] = json_ld_price
                validation_warnings.append(
                    f"JSON-LD price override: LLM=${llm_price:,.0f} vs JSON-LD=${json_ld_price:,.0f}"
                )
            else:
                logger.info(f"    Price verified: LLM=${llm_price:,.0f} matches JSON-LD (diff={price_diff_pct:.0f}%)")

    # Override LLM description with JSON-LD description when it's more complete.
    # JSON-LD Product.description contains the FULL seller narrative; the LLM
    # sometimes only sees a truncated "Show More" preview in the visible DOM,
    # or obeys a legacy brief-summary instruction. Always prefer the structured
    # ground truth when it exists and is substantially longer than the LLM's.
    if json_ld_description:
        llm_description = data.get("description") or ""
        llm_desc_len = len(llm_description)
        jsonld_desc_len = len(json_ld_description)
        # Override if JSON-LD is meaningfully longer (30%+ more content) or if
        # the LLM produced nothing / near-nothing.
        if jsonld_desc_len > max(llm_desc_len * 1.3, llm_desc_len + 200):
            logger.info(
                f"    JSON-LD description override: LLM={llm_desc_len} chars vs "
                f"JSON-LD={jsonld_desc_len} chars — using full JSON-LD description."
            )
            data["description"] = json_ld_description
            validation_warnings.append(
                f"JSON-LD description override: LLM={llm_desc_len} chars -> JSON-LD={jsonld_desc_len} chars"
            )
        else:
            logger.debug(
                f"    Description: LLM={llm_desc_len} chars, JSON-LD={jsonld_desc_len} chars "
                f"— keeping LLM output"
            )

    steps.append({
        "step_number": 4,
        "stage_name": "validation",
        "timestamp": now_iso,
        "duration_ms": validation_ms,
        "success": len(validation_errors) == 0,
        "validation_errors": validation_errors if validation_errors else None,
        "validation_warnings": validation_warnings if validation_warnings else None,
        "decision": "json_ld_override" if json_ld_price is not None and data.get("price") == json_ld_price else "llm_accepted",
        "metadata": {
            "json_ld_price": json_ld_price,
            "llm_price": data.get("price"),
        },
    })

    # Step 5: Final output
    steps.append({
        "step_number": 5,
        "stage_name": "final_output",
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "duration_ms": 0.1,
        "success": True,
        "metadata": {
            "field_count": field_count,
            "title": data.get("title", "")[:80],
            "source_fixture": f"{site}/{name}",
        },
    })

    # Determine image source before building metadata
    # post_process_extracted_data already normalises "images" → "image_urls" and
    # "main_image" → "main_image_url", so we only need to check the canonical names.
    # An empty list [] counts as "no images" (bool([]) is False).
    llm_has_images = bool(data.get("image_urls"))
    llm_has_main = bool(data.get("main_image_url"))

    # Ground truth comparison (if available)
    total_ms = (time.time() - pipeline_start) * 1000
    gt_data = _load_ground_truth()
    gt_key = f"{site}/{name}"
    gt_comparison = None
    if gt_key in gt_data:
        gt_comparison = _compare_to_ground_truth(
            data, gt_data[gt_key], MARKETPLACE_FIELD_CHECKS, MARKETPLACE_CRITICAL_FIELDS,
        )
        logger.info(
            f"    Ground truth: {gt_comparison['fields_passed']}/{gt_comparison['fields_checked']} "
            f"fields match ({gt_comparison['critical_failures']} critical failures)"
        )

    data["_extraction_metadata"] = {
        "source_fixture": f"{site}/{name}",
        "source_url": url,
        "extraction_quality": result.quality_score,
        "extraction_completeness": result.quality_score,
        "extracted_at": datetime.now(timezone.utc).isoformat(),
        "images_from_preprocessing": images[:10],
        "json_ld_price": json_ld_price,
        # Enriched observability fields
        "llm_model": _llm_config.model_name if _llm_config else None,
        "llm_duration_ms": round(llm_ms, 1),
        "total_duration_ms": round(total_ms, 1),
        "token_count": result.tokens_used,
        "preprocessing_reduction_pct": round(reduction_pct, 1),
        "template_used": template.__class__.__name__ if template else None,
        "json_ld_price_override": json_ld_price is not None and data.get("price") == json_ld_price,
        "images_source": "llm" if llm_has_images else ("preprocessing" if images else "none"),
        "image_count": len(data.get("image_urls", []) or []),
        "validation_warnings": validation_warnings if validation_warnings else [],
        "html_expansion_count": expansion_count,
        "ground_truth_comparison": gt_comparison,
    }

    # Use preprocessing images as fallback when the LLM didn't extract any
    if images and not llm_has_images:
        data["image_urls"] = images[:10]
        logger.info(f"    Using {len(images[:10])} preprocessing images (LLM returned none)")
    if images and not llm_has_main:
        data["main_image_url"] = images[0]

    logger.info(
        f"    Extracted: title='{data.get('title', 'N/A')[:50]}', "
        f"price={data.get('price')}, year={data.get('year')}, "
        f"quality={result.quality_score:.2f}"
    )

    # Report pipeline capture for admin dashboard visibility
    total_ms = (time.time() - pipeline_start) * 1000
    await _report_pipeline_capture(
        url=url,
        success=True,
        quality_score=result.quality_score,
        duration_ms=total_ms,
        extracted_data=data,
        error_message=None,
        steps=steps,
        raw_html=html,
        page_title=f"{site}/{name}",
    )

    return data


async def extract_sailboatdata_specs(
    name: str, html: str, url: str,
    request_logger=None,
) -> Optional[Dict[str, Any]]:
    """Extract boat specifications from a sailboatdata.com fixture.

    Runs the DB-driven :class:`ExtractionPipeline` against the
    ``sailboat_specs`` template. The site profile's
    ``pre_extraction_hook`` (``services.site_hooks.sailboatdata.extract_spec_table``)
    parses the structured spec table before the LLM call so
    deterministic fields bypass the LLM entirely.
    """
    from dependency_injection import get_extraction_pipeline
    from config import get_config
    _llm_config = get_config().llm

    boat_name = name.replace("-", " ").title()
    logger.info(f"  Extracting specs: sailboatdata/{name} ({boat_name})")
    pipeline_start = time.time()
    steps: List[Dict[str, Any]] = []
    now_iso = datetime.now(timezone.utc).isoformat()

    # Force-expand collapsed/hidden content (SailboatData uses <details> for spec sections)
    from utils.html_expander import expand_all_content
    html, expansion_count = expand_all_content(html)
    if expansion_count > 0:
        logger.info(f"    Pre-extraction HTML expansion: {expansion_count} elements expanded")

    pipeline = get_extraction_pipeline()
    if pipeline is None:
        raise RuntimeError(
            "ExtractionPipeline unavailable — fixture tool cannot extract "
            "sailboatdata specs without the LlmClient singleton initialized."
        )

    # Step 1: LLM spec extraction
    llm_start = time.time()
    try:
        result = await pipeline.extract(
            content=html,
            url=url,
            template_key="sailboat_specs",
        )
    except Exception as e:
        llm_ms = (time.time() - llm_start) * 1000
        logger.error(f"    Spec extraction failed: {e}")
        steps.append({
            "step_number": 1,
            "stage_name": "llm_execution",
            "timestamp": now_iso,
            "duration_ms": llm_ms,
            "success": False,
            "error": str(e),
            "llm_model": _llm_config.model_name if _llm_config else None,
            "metadata": {"extraction_type": "sailboatdata"},
        })
        total_ms = (time.time() - pipeline_start) * 1000
        await _report_pipeline_capture(
            url=url, success=False, quality_score=0.0,
            duration_ms=total_ms, extracted_data=None,
            error_message=str(e), steps=steps,
            raw_html=html, page_title=f"sailboatdata/{name}",
        )
        return None

    llm_ms = (time.time() - llm_start) * 1000

    # Fail-fast on deterministic budget errors (see marketplace extractor).
    if result.error and result.error.startswith("token_budget_invalid"):
        raise TokenBudgetInvalidError(result.error)

    if not result.success or not result.extracted_data:
        # Richer error signal than the previous bare "No specs extracted".
        error_msg = (
            result.error
            or ("; ".join(result.validation_errors) if getattr(result, "validation_errors", None) else None)
            or "No specs extracted"
        )
        logger.warning(f"    Spec extraction failed: {error_msg}")
        steps.append({
            "step_number": 1,
            "stage_name": "llm_execution",
            "timestamp": now_iso,
            "duration_ms": llm_ms,
            "success": False,
            "error": error_msg,
            "llm_model": _llm_config.model_name if _llm_config else None,
            "metadata": {"extraction_type": "sailboatdata"},
        })
        total_ms = (time.time() - pipeline_start) * 1000
        await _report_pipeline_capture(
            url=url, success=False, quality_score=0.0,
            duration_ms=total_ms, extracted_data=None,
            error_message=error_msg,
            steps=steps,
            raw_html=html, page_title=f"sailboatdata/{name}",
        )
        return None

    specs = result.extracted_data
    field_count = len([v for v in specs.values() if v is not None]) if specs else 0
    steps.append({
        "step_number": 1,
        "stage_name": "llm_execution",
        "timestamp": now_iso,
        "duration_ms": llm_ms,
        "success": True,
        "llm_model": _llm_config.model_name if _llm_config else None,
        "field_count": field_count,
        "completeness_score": result.quality_score,
        "content_accuracy_score": result.quality_score,
        "metadata": {
            "extraction_type": "sailboatdata",
            "boat_name": boat_name,
            "quality_score": result.quality_score,
            "spec_fields": list(specs.keys())[:20],
        },
    })

    # Step 2: Final output
    steps.append({
        "step_number": 2,
        "stage_name": "final_output",
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "duration_ms": 0.1,
        "success": True,
        "metadata": {
            "field_count": field_count,
            "boat_name": boat_name,
            "source_fixture": f"sailboatdata/{name}",
        },
    })

    # Ground truth comparison for sailboatdata (if available)
    total_ms = (time.time() - pipeline_start) * 1000
    gt_data = _load_ground_truth()
    gt_key = f"sailboatdata/{name}"
    gt_comparison = None
    if gt_key in gt_data:
        gt_comparison = _compare_to_ground_truth(
            specs, gt_data[gt_key], SPEC_FIELD_CHECKS, SPEC_CRITICAL_FIELDS,
        )
        logger.info(
            f"    Ground truth: {gt_comparison['fields_passed']}/{gt_comparison['fields_checked']} "
            f"fields match ({gt_comparison['critical_failures']} critical failures)"
        )

    specs["_extraction_metadata"] = {
        "source_fixture": f"sailboatdata/{name}",
        "source_url": url,
        "extraction_quality": result.quality_score,
        "extracted_at": datetime.now(timezone.utc).isoformat(),
        # Enriched observability fields
        "llm_model": _llm_config.model_name if _llm_config else None,
        "llm_duration_ms": round(llm_ms, 1),
        "total_duration_ms": round(total_ms, 1),
        "token_count": result.tokens_used,
        "html_expansion_count": expansion_count,
        "ground_truth_comparison": gt_comparison,
    }

    logger.info(
        f"    Extracted: {specs.get('make', 'N/A')} {specs.get('model', 'N/A')}, "
        f"LOA={specs.get('length_overall')}, beam={specs.get('beam')}, "
        f"quality={result.quality_score:.2f}"
    )

    # Report pipeline capture for admin dashboard visibility
    total_ms = (time.time() - pipeline_start) * 1000
    await _report_pipeline_capture(
        url=url,
        success=True,
        quality_score=result.quality_score,
        duration_ms=total_ms,
        extracted_data=specs,
        error_message=None,
        steps=steps,
        raw_html=html,
        page_title=f"sailboatdata/{name}",
    )

    return specs


async def generate_seed_data_json(
    listings: List[Dict[str, Any]],
    specs: List[Dict[str, Any]],
    output_path: Path,
):
    """Generate the seed data JSON file for BoatSeeder.cs."""

    seed_listings = [_normalize_listing_for_seed(l, i) for i, l in enumerate(listings)]
    seed_specs = [_normalize_spec_for_seed(s) for s in specs]

    # ── Reclassify any non-canonical classification fields ──
    # Uses trivial map first (case/abbreviations), then ONE batched LLM call for
    # anything the trivial pass can't resolve. Strict validation nulls anything
    # the LLM returns that isn't in the canonical set.
    seed_listings, seed_specs = await reclassify_non_canonical_fields(
        seed_listings, seed_specs, LLM_SERVER_URL,
    )

    seed_data = {
        "generatedAt": datetime.now(timezone.utc).isoformat(),
        "generatedBy": "extract_fixtures.py",
        "description": "Real boat data extracted from captured web page fixtures via LLM. Used by BoatSeeder.cs for realistic seed data.",
        "listings": seed_listings,
        "boatModels": seed_specs,
    }

    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(seed_data, indent=2, default=str), encoding="utf-8")
    logger.info(f"Seed data written to {output_path}")
    logger.info(f"  {len(seed_listings)} listings, {len(seed_specs)} boat model specs")
    return seed_data


def _write_pipeline_report(
    listings: List[Dict[str, Any]],
    specs: List[Dict[str, Any]],
    output_dir: Path,
):
    """Write a machine-parseable JSON pipeline execution report.

    Generates Data/SeedData/extraction_report.json with per-fixture quality
    data, ground truth summaries, edge case tracking, and timing information.
    """
    from config import get_config
    _llm_config = get_config().llm

    per_fixture = []
    # Marketplace per-fixture entries
    marketplace_gt_checked = 0
    marketplace_gt_all_critical_pass = True
    marketplace_gt_pass_rates = []
    json_ld_overrides = []
    preprocessing_image_fallbacks = []
    html_expansions = []

    for listing in listings:
        meta = listing.get("_extraction_metadata", {})
        fixture_name = meta.get("source_fixture", "unknown")
        gt = meta.get("ground_truth_comparison")
        gt_pass_rate = gt["pass_rate"] if gt else None
        gt_critical = gt["critical_failures"] if gt else None

        if gt:
            marketplace_gt_checked += 1
            marketplace_gt_pass_rates.append(gt["pass_rate"])
            if gt["critical_failures"] > 0:
                marketplace_gt_all_critical_pass = False

        # Track edge cases
        if meta.get("json_ld_price_override"):
            json_ld_overrides.append(fixture_name)
        if meta.get("images_source") == "preprocessing":
            preprocessing_image_fallbacks.append(fixture_name)
        if meta.get("html_expansion_count", 0) > 0:
            html_expansions.append(fixture_name)

        per_fixture.append({
            "fixture": fixture_name,
            "type": "listing",
            "quality_score": meta.get("extraction_quality", 0),
            "completeness_score": meta.get("extraction_completeness", 0),
            "duration_ms": meta.get("total_duration_ms", 0),
            "ground_truth_pass_rate": gt_pass_rate,
            "critical_failures": gt_critical,
        })

    # Sailboatdata per-fixture entries
    specs_gt_checked = 0
    specs_gt_all_critical_pass = True
    specs_gt_pass_rates = []

    for spec in specs:
        meta = spec.get("_extraction_metadata", {})
        fixture_name = meta.get("source_fixture", "unknown")
        gt = meta.get("ground_truth_comparison")
        gt_pass_rate = gt["pass_rate"] if gt else None
        gt_critical = gt["critical_failures"] if gt else None

        if gt:
            specs_gt_checked += 1
            specs_gt_pass_rates.append(gt["pass_rate"])
            if gt["critical_failures"] > 0:
                specs_gt_all_critical_pass = False

        per_fixture.append({
            "fixture": fixture_name,
            "type": "specs",
            "quality_score": meta.get("extraction_quality", 0),
            "completeness_score": None,
            "duration_ms": meta.get("total_duration_ms", 0),
            "ground_truth_pass_rate": gt_pass_rate,
            "critical_failures": gt_critical,
        })

    # Compute aggregate quality scores
    all_quality = [f["quality_score"] for f in per_fixture if f["quality_score"]]
    avg_quality = sum(all_quality) / len(all_quality) if all_quality else 0
    all_durations = [f["duration_ms"] for f in per_fixture if f["duration_ms"]]
    total_duration = sum(all_durations)

    report = {
        "generated_at": datetime.now(timezone.utc).isoformat(),
        "llm_model": _llm_config.model_name if _llm_config else None,
        "total_fixtures_processed": len(listings) + len(specs),
        "marketplace_extracted": len(listings),
        "specs_extracted": len(specs),
        "total_duration_ms": round(total_duration, 1),
        "avg_quality_score": round(avg_quality, 3),
        "ground_truth_summary": {
            "marketplace": {
                "checked": marketplace_gt_checked,
                "all_critical_pass": marketplace_gt_all_critical_pass,
                "avg_pass_rate": round(
                    sum(marketplace_gt_pass_rates) / len(marketplace_gt_pass_rates), 3
                ) if marketplace_gt_pass_rates else None,
            },
            "sailboatdata": {
                "checked": specs_gt_checked,
                "all_critical_pass": specs_gt_all_critical_pass,
                "avg_pass_rate": round(
                    sum(specs_gt_pass_rates) / len(specs_gt_pass_rates), 3
                ) if specs_gt_pass_rates else None,
            },
        },
        "edge_cases": {
            "json_ld_overrides": json_ld_overrides,
            "preprocessing_image_fallbacks": preprocessing_image_fallbacks,
            "html_expansions": html_expansions,
        },
        "per_fixture": per_fixture,
    }

    report_path = output_dir / "extraction_report.json"
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(json.dumps(report, indent=2, default=str), encoding="utf-8")
    logger.info(f"Pipeline report written to {report_path}")
    return report


def _init_request_logger() -> Optional[Any]:
    """Initialize the LLM request logger for audit logging.

    Wires up the same LlmRequestLogger + AspNetClient pipeline used in production
    so every LLM call during fixture extraction is logged to the AI audit tables
    in the .NET backend database.

    Returns the logger instance, or None if the backend is unreachable.
    """
    try:
        from integrations.aspnet_http_client import get_aspnet_http_client
        from integrations.llm_request_logger import LlmRequestLogger

        # Log the backend URL so we can see where audit logs will be sent
        backend_url = os.environ.get("ASPNET_BASE_URL", "")
        if not backend_url:
            from config import config
            backend_url = config.get("ASPNET_BASE_URL", "")
        if not backend_url:
            logger.warning(
                "ASPNET_BASE_URL not configured - LLM request audit logging disabled. "
                "Set ASPNET_BASE_URL to the .NET backend URL to enable audit logging."
            )
            return None

        logger.info(f"Connecting audit logger to backend at: {backend_url}")

        aspnet_client = get_aspnet_http_client()
        if not aspnet_client:
            logger.warning("AspNetHttpClient not available - LLM request audit logging disabled")
            return None

        request_logger = LlmRequestLogger(
            aspnet_client=aspnet_client,
            batch_size=10,              # Smaller batches for short-lived subprocess
            flush_interval_seconds=5.0,
            enabled=True,
        )
        logger.info(
            f"LLM request audit logger initialized - "
            f"extraction calls will be logged to {backend_url}"
        )
        return request_logger
    except Exception as e:
        logger.warning(f"Could not initialize LLM request logger (non-fatal): {e}")
        return None


async def _mark_db_seeded_as_completed(
    marketplace_fixtures: List[Tuple[str, str, Path]],
    spec_fixtures: List[Tuple[str, str, Path]],
    completed_fixtures: List[str],
) -> int:
    """Query the .NET backend for already-seeded fixtures and add them to
    completed_fixtures in place.

    For marketplace fixtures: match each fixture's metadata URL against
    BoatListing.SourceUrl values in the DB.

    For spec fixtures: match on the spec metadata (make/model from
    the fixture's captured info) — sailboatdata fixtures are named
    like "catalina-30" but the DB stores Make/Model separately, so we
    fall back to a fixture-name substring match against "make|model".

    Returns the number of NEW fixtures added to completed_fixtures.
    """
    try:
        from integrations.aspnet_http_client import get_aspnet_http_client
        client = get_aspnet_http_client()
        if not client:
            return 0
        completed_set = set(completed_fixtures)
        data = await client.get_fixture_seed_completed()
        db_urls = {_normalize_url_for_match(u) for u in data.get("listing_urls", []) if u}
        db_model_keys = {k.lower() for k in data.get("model_keys", []) if k}

        added = 0

        for site, name, fixture_dir in marketplace_fixtures:
            fixture_key = f"{site}/{name}"
            if fixture_key in completed_set:
                continue
            try:
                _html, meta = load_fixture(fixture_dir)
            except Exception:
                continue
            url = (meta or {}).get("url")
            if not url:
                continue
            if _normalize_url_for_match(url) in db_urls:
                completed_fixtures.append(fixture_key)
                completed_set.add(fixture_key)
                added += 1
                logger.debug(f"DB dedupe: {fixture_key} already seeded (SourceUrl match)")

        for site, name, fixture_dir in spec_fixtures:
            fixture_key = f"{site}/{name}"
            if fixture_key in completed_set:
                continue
            # Spec fixture names encode make-model, e.g. "catalina-30".
            # Match any DB Boats row whose "make|model" lowercased contains
            # the fixture name's tokens.
            fname = name.lower().replace("_", "-")
            for key in db_model_keys:
                # key is "Make|Model"; collapse to "make-model" for loose match
                collapsed = key.replace("|", "-").replace(" ", "-")
                if collapsed == fname or (collapsed and (collapsed in fname or fname in collapsed)):
                    completed_fixtures.append(fixture_key)
                    completed_set.add(fixture_key)
                    added += 1
                    logger.debug(f"DB dedupe: {fixture_key} already seeded (Make/Model match '{key}')")
                    break

        return added
    except Exception as e:
        logger.warning(f"DB-backed resume check failed (continuing without): {e}")
        return 0


async def _replay_stranded_listings_to_db(
    extracted_listings: List[Dict[str, Any]],
    extracted_specs: List[Dict[str, Any]],
) -> int:
    """Re-publish every extracted item from progress.json as a seed_item.

    The .NET receiver (`SeedSingleListingAsync` / `SeedSingleBoatModelAsync`)
    is idempotent — it dedups on SourceUrl/Title/Make+Model+Year+City — so
    we can safely re-emit the full set without first asking the backend
    which rows it already has. This keeps the path resilient when the
    backend's seed-state endpoint is unavailable (which is the exact
    scenario that strands listings in the first place).

    Returns the number of items the publisher accepted.
    """
    if not extracted_listings and not extracted_specs:
        return 0

    logger.info(
        f"Stranded-listing replay: re-publishing {len(extracted_listings)} listings "
        f"and {len(extracted_specs)} specs from extraction_progress.json to the seed stream"
    )

    try:
        from integrations.callback_publisher import get_callback_publisher

        publisher = get_callback_publisher()
        if not publisher:
            logger.warning("Stranded-listing replay: callback_publisher unavailable — skipping")
            return 0

        replayed = 0

        for idx, listing in enumerate(extracted_listings):
            try:
                seed_item = _normalize_listing_for_seed(listing, idx)
                item_id = await publisher.report_fixture_seed_item("listing", seed_item)
                if item_id:
                    replayed += 1
            except Exception as exc:
                logger.warning(
                    f"Stranded-listing replay: failed for index {idx}: {exc}"
                )

        for spec_idx, spec in enumerate(extracted_specs):
            make = (spec.get("make") or "").strip()
            model = (spec.get("model") or "").strip()
            if not make or not model:
                continue
            try:
                seed_item = _normalize_spec_for_seed(spec)
                item_id = await publisher.report_fixture_seed_item("model", seed_item)
                if item_id:
                    replayed += 1
            except Exception as exc:
                logger.warning(
                    f"Stranded-spec replay: failed for {make}|{model} ({spec_idx}): {exc}"
                )

        logger.info(f"Stranded-listing replay: published {replayed} seed_item messages")
        return replayed
    except Exception as exc:
        logger.warning(f"Stranded-listing replay aborted: {exc}")
        return 0


MAX_FIXTURE_RETRIES = 2
RETRY_BACKOFF_SECONDS = 10
# Extended backoff when we detect the LLM backend is actually dead (HTTP 5xx
# cascade / circuit breaker open). Gives the llama-server container time to
# be auto-restarted by docker or manually recovered.
LLM_DEAD_BACKOFF_SECONDS = 45

# Per-fixture wall-clock budget (seconds). Prevents a single hung fixture
# from starving the entire pipeline. 1800s (30 minutes) gives a slow LLM call
# multiple attempts before moving on, preventing one stuck fixture from
# blocking all others indefinitely.
_PER_FIXTURE_BUDGET_SECONDS = 1800


async def _llm_backend_is_alive() -> bool:
    """Fast probe to check whether ANY configured LLM server is reachable.

    Uses GET /v1/models only — never sends chat/completion requests, which
    would trigger model loading on llama-server and waste GPU memory.

    Returns True if at least one server responds 2xx, False otherwise.
    """
    try:
        import httpx

        server_urls_str = os.environ.get("LLM_SERVER_URLS", "")
        if server_urls_str:
            server_urls = [u.strip().rstrip("/") for u in server_urls_str.split(",") if u.strip()]
        else:
            server_urls = [os.environ.get("LLM_SERVER_URL", DEFAULT_LLM_URL).rstrip("/")]

        client = get_client(HttpClientKind.Tool)
        for url in server_urls:
            try:
                r = await client.get(
                    f"{url}/v1/models",
                    timeout=httpx.Timeout(
                        connect=5.0, read=5.0, write=5.0, pool=5.0,
                    ),
                )
                if 200 <= r.status_code < 300:
                    return True
            except Exception as e:
                logger.debug(f"LLM probe failed for {url}: {type(e).__name__}: {e}")
                continue
        return False
    except Exception as e:
        logger.debug(f"LLM backend probe failed: {type(e).__name__}: {e}")
        return False


async def _dotnet_backend_is_alive() -> bool:
    """Check if the .NET backend is reachable, with two short retries.

    If the backend is genuinely down, there's no point extracting data —
    results can't be stored or reported. But a single failed probe is not
    a verdict: `dotnet watch` hot-reloads briefly drop the connection,
    and on a stack that was healthy 30s ago a one-off 503 / timeout is
    almost always transient. We give it three quick chances (300ms apart)
    so an in-flight rebuild doesn't kill an entire extraction run.
    """
    import asyncio as _asyncio
    import httpx
    backend_url = os.environ.get("ASPNET_BASE_URL", "").rstrip("/")
    if not backend_url:
        return False

    client = get_client(HttpClientKind.Tool)
    for attempt in range(3):
        try:
            r = await client.get(
                f"{backend_url}/api/health",
                timeout=httpx.Timeout(connect=5.0, read=5.0, write=5.0, pool=5.0),
            )
            if 200 <= r.status_code < 300:
                return True
        except Exception:
            pass
        if attempt < 2:
            await _asyncio.sleep(0.3)
    return False


async def _extract_with_retry(
    extract_fn,
    fixture_key: str,
    max_retries: int = MAX_FIXTURE_RETRIES,
    per_fixture_budget: float = _PER_FIXTURE_BUDGET_SECONDS,
    **kwargs,
) -> Optional[Dict[str, Any]]:
    """Call an extraction function with retry logic and per-fixture timeout.

    On failure, retries the same extraction with backoff. The LLM processor
    handles per-server retries internally (retrying on the same server before
    failing over to the next). This function provides fixture-level retries
    on top of that.

    Each attempt is bounded by the remaining per-fixture budget. If the budget
    is exhausted, a failure pipeline capture is reported so the admin dashboard
    shows what happened (instead of the fixture silently disappearing).

    Args:
    extract_fn: The async extraction function to call.
    fixture_key: Human-readable fixture identifier for logging.
    max_retries: Maximum number of retry attempts after the initial failure.
    per_fixture_budget: Maximum wall-clock seconds for all attempts combined.
    **kwargs: Arguments passed through to extract_fn.

    Returns:
    Extracted data dict on success, or None if all attempts fail.
    """
    budget_start = time.time()

    for attempt in range(1 + max_retries):
        # Stop immediately if the .NET backend is unreachable — extraction
        # results can't be stored, so burning GPU cycles is pointless.
        if not await _dotnet_backend_is_alive():
            raise BackendUnavailableError(
                f".NET backend is down — aborting extraction for {fixture_key}. "
                f"No point extracting data that can't be stored."
            )

        elapsed = time.time() - budget_start
        remaining = per_fixture_budget - elapsed

        # Not enough time for a meaningful extraction — bail out
        if remaining <= 60:
            logger.error(
                f"  Per-fixture budget exhausted for {fixture_key} "
                f"({elapsed:.0f}s / {per_fixture_budget:.0f}s used). "
                f"Not enough time for another attempt."
            )
            break

        if attempt > 0:
            # Before sleeping, probe whether the LLM backend is alive. If the
            # previous attempt hit a 5xx cascade (llama-server worker crashed),
            # immediate retry will just hit the same dead backend — use an
            # extended cooldown so docker healthcheck/manual restart can recover.
            backend_alive = await _llm_backend_is_alive()
            if backend_alive:
                backoff = RETRY_BACKOFF_SECONDS * (2 ** (attempt - 1))  # 10s, 20s
            else:
                backoff = LLM_DEAD_BACKOFF_SECONDS
                logger.warning(
                    f"  LLM backend probe failed before retry — extending backoff "
                    f"to {backoff}s to allow recovery."
                )
            logger.warning(
                f"  Retrying {fixture_key} (attempt {attempt + 1}/{1 + max_retries}, "
                f"budget {remaining:.0f}s remaining) "
                f"after {backoff}s backoff..."
            )
            await asyncio.sleep(backoff)
            remaining = per_fixture_budget - (time.time() - budget_start)
            if remaining <= 60:
                logger.error(f"  Budget expired during backoff for {fixture_key}.")
                break

        try:
            result = await asyncio.wait_for(
                extract_fn(**kwargs),
                timeout=remaining,
            )
        except TokenBudgetInvalidError as budget_err:
            # Deterministic failure — retrying will hit the same error with
            # the same budget math. Surface the config bug loudly instead
            # of wasting 30+ seconds of backoff.
            logger.error(
                f"  FAIL-FAST {fixture_key}: token budget is misconfigured "
                f"and cannot be satisfied. No retry. {budget_err}"
            )
            url = kwargs.get("url", "unknown")
            raw_html = kwargs.get("html")
            elapsed_total = time.time() - budget_start
            await _report_pipeline_capture(
                url=url, success=False, quality_score=0.0,
                duration_ms=elapsed_total * 1000, extracted_data=None,
                error_message=f"token_budget_invalid: {budget_err}",
                steps=[{
                    "step_number": 1,
                    "stage_name": "token_budget",
                    "timestamp": datetime.now(timezone.utc).isoformat(),
                    "duration_ms": 0,
                    "success": False,
                    "error": str(budget_err),
                }],
                raw_html=raw_html,
                page_title=fixture_key,
            )
            return None
        except asyncio.TimeoutError:
            elapsed_total = time.time() - budget_start
            logger.error(
                f"  Per-fixture TIMEOUT for {fixture_key} on attempt {attempt + 1} "
                f"({elapsed_total:.0f}s elapsed, budget={per_fixture_budget:.0f}s). "
                f"Extraction was killed mid-flight."
            )
            # The extraction function was cancelled and never got to report its
            # own pipeline capture. Report a failure so the dashboard shows it.
            url = kwargs.get("url", "unknown")
            raw_html = kwargs.get("html")
            page_title = fixture_key
            await _report_pipeline_capture(
                url=url, success=False, quality_score=0.0,
                duration_ms=elapsed_total * 1000, extracted_data=None,
                error_message=(
                    f"Per-fixture timeout: extraction killed after {elapsed_total:.0f}s "
                    f"(budget={per_fixture_budget:.0f}s, attempt {attempt + 1}/{1 + max_retries})"
                ),
                steps=[{
                    "step_number": 1,
                    "stage_name": "timeout",
                    "timestamp": datetime.now(timezone.utc).isoformat(),
                    "duration_ms": elapsed_total * 1000,
                    "success": False,
                    "error": f"Per-fixture budget exhausted ({per_fixture_budget:.0f}s)",
                }],
                raw_html=raw_html,
                page_title=page_title,
            )
            break  # Budget fully consumed
        except Exception as e:
            # Unexpected error — the extraction function should have handled its
            # own exceptions, so this is a programming bug or infrastructure issue.
            logger.error(
                f"  Unexpected error in {fixture_key} (attempt {attempt + 1}): "
                f"{type(e).__name__}: {e}"
            )
            result = None

        if result is not None:
            if attempt > 0:
                logger.info(f"  Retry succeeded for {fixture_key} on attempt {attempt + 1}")
            return result

    total_elapsed = time.time() - budget_start
    logger.error(
        f"  FAILED: {fixture_key} — all {1 + max_retries} attempts failed "
        f"after {total_elapsed:.0f}s. Skipping fixture."
    )
    return None


async def _release_distributed_slots_on_exit() -> None:
    """Release every distributed semaphore slot held by this subprocess.

    The subprocess can be SIGTERM'd by the parent service's cancel path
    (``fixture_pipeline_api.py`` ``os.killpg(SIGTERM)``). Without this
    cleanup, Redis holds the slot keys until their TTL expires (up to
    20 min), silently blocking the next subprocess from acquiring the
    same slot. We call ``release_all_owned`` so the next subprocess can
    start immediately.
    """
    try:
        from transport import transport_lifecycle
        # The router instance carries the distributed_semaphore reference.
        router = getattr(transport_lifecycle, "_router", None)
        sem = getattr(router, "_distributed_sem", None) if router else None
        if sem is None:
            # Fallback: the composite transport (via ensure_transport_ready)
            # constructs a local reference we can reach through its module.
            # We don't have a canonical getter, so skip silently rather than
            # invent one.
            return
        released = await sem.release_all_owned()
        if released:
            logger.info("Shutdown cleanup: released %d distributed slot(s)", released)
    except Exception as exc:
        # Never crash the shutdown path.
        logger.debug("Shutdown cleanup: release_all_owned failed: %s", exc)


def _install_shutdown_signal_handlers(loop: asyncio.AbstractEventLoop) -> None:
    """Install SIGTERM/SIGINT handlers that release distributed slots before exit.

    Uses ``loop.add_signal_handler`` so the release runs inside the event loop
    (async Redis call). On first signal we kick off the cleanup coroutine and
    then cancel the main task so ``asyncio.run`` unwinds cleanly.
    """
    import signal

    triggered = {"done": False}

    def _handle(signum: int) -> None:
        if triggered["done"]:
            return
        triggered["done"] = True
        logger.info("Received signal %d — releasing distributed slots and exiting", signum)

        async def _shutdown():
            try:
                await _release_distributed_slots_on_exit()
            finally:
                # Cancel all tasks except ourselves so asyncio.run terminates.
                for task in asyncio.all_tasks(loop):
                    if task is not asyncio.current_task():
                        task.cancel()

        asyncio.ensure_future(_shutdown(), loop=loop)

    for sig in (signal.SIGTERM, signal.SIGINT):
        try:
            loop.add_signal_handler(sig, _handle, sig)
        except (NotImplementedError, RuntimeError):
            # add_signal_handler isn't available on Windows / in threads.
            # Non-fatal — cleanup best-effort on platforms where supported.
            pass


async def _init_callback_publisher_for_subprocess():
    """Install a process-global CallbackPublisher so report_* helpers can
    publish to Redis Streams from this subprocess.

    The FastAPI app installs the publisher in its lifespan startup, but
    `extract_fixtures.py` runs as a forked subprocess and starts with a
    blank module state — without this init, every
    `client.report_pipeline_capture(...)`, `client.report_dom_capture(...)`,
    and `client.report_fixture_seed_item(...)` silently no-ops because
    `get_callback_publisher()` returns None. That's how a freshly-wiped DB
    saw zero ExtractionPipelineCaptures / DomReplayCaptures despite the
    pipeline running cleanly end-to-end.
    """
    try:
        import redis.asyncio as aioredis
        from config import config as runtime_config
        from streams import RedisStreamPublisher
        from integrations.callback_publisher import (
            CallbackPublisher,
            get_callback_publisher,
            set_callback_publisher,
        )

        if get_callback_publisher() is not None:
            return

        redis_url = runtime_config.get("REDIS_URL", "") or os.environ.get("REDIS_URL", "")
        if not redis_url:
            logger.warning(
                "Subprocess publisher init: REDIS_URL not configured — "
                "stream emits (seed_item, dom_capture, pipeline_capture) will be skipped."
            )
            return

        client = aioredis.from_url(redis_url, decode_responses=True, socket_connect_timeout=5)
        await client.ping()
        stream_publisher = RedisStreamPublisher(client)
        await stream_publisher.initialize_streams()
        set_callback_publisher(CallbackPublisher(stream_publisher))
        logger.info("Subprocess CallbackPublisher installed (Redis Streams ready)")
    except Exception as e:
        logger.warning(
            "Subprocess CallbackPublisher init failed: %s — pipeline_capture / "
            "dom_capture / seed_item events will not reach the backend stream.",
            e,
        )


async def async_main(args):
    """Async entry point."""
    if _FROM_SERVICE:
        logger.info("Initializing config from backend (launched from fixture pipeline service)...")
    else:
        logger.info("Initializing config providers (standalone mode)...")
    _init_config_providers()
    await _init_async_config_providers()

    # Wire up the callback publisher so per-fixture stream emits land in
    # Redis. Without this, the .NET stream consumer sees nothing and the
    # ExtractionPipelineCaptures / DomReplayCaptures / BoatListings tables
    # never grow — even though extract_fixtures.py thinks it succeeded.
    await _init_callback_publisher_for_subprocess()

    # Gap 1 fix: subprocess must explicitly init the transport so the
    # balancer, health monitor, and provider manager are wired. Without
    # this, get_transport() returns a bare CompositeTransport with no
    # servers and every extraction fails with "No server balancer
    # configured".
    from transport import ensure_transport_ready
    try:
        await ensure_transport_ready()
    except Exception as exc:
        logger.warning("Transport init failed (will still attempt extraction): %s", exc)

    # Register shutdown-signal handlers AFTER transport init so the
    # distributed_semaphore exists and we can release slots on SIGTERM.
    _install_shutdown_signal_handlers(asyncio.get_running_loop())

    # Model Lab mode runs a single source against N models and emits a
    # comparison report. It short-circuits the normal marketplace/spec
    # loop below.
    if getattr(args, "mode", "full") == "model-lab":
        return await run_model_lab(args)
    if getattr(args, "mode", "full") == "batch-model-lab":
        return await run_batch_model_lab(args)

    # Discover fixtures
    site_filter = None
    if args.marketplace_only:
        site_filter = MARKETPLACE_SITES
    elif args.specs_only:
        site_filter = SPEC_SITES

    fixtures = discover_fixtures(site_filter)
    if not fixtures:
        logger.error(
            "No fixtures found. Run capture first:\n"
            "  python tools/capture_fixture.py --manifest tools/capture_manifest.json"
        )
        sys.exit(1)

    marketplace_fixtures = [(s, n, d) for s, n, d in fixtures if s in MARKETPLACE_SITES]
    spec_fixtures = [(s, n, d) for s, n, d in fixtures if s in SPEC_SITES]
    logger.info(f"Found {len(marketplace_fixtures)} marketplace + {len(spec_fixtures)} spec fixtures")

    if args.dry_run:
        print("\n--- Dry Run: Would extract these fixtures ---")
        for site, name, fixture_dir in fixtures:
            html, meta = load_fixture(fixture_dir)
            ftype = meta.get("type", "listing") if meta else "unknown"
            print(f"  {site}/{name:30s} ({len(html):>10,} bytes, type={ftype})")
        return

    # Check LLM server - warn but don't abort, real extractions may still work
    llm_healthy = check_llm_server_health()
    if not llm_healthy:
        logger.warning("LLM server is not running or has no models. Will attempt extraction anyway.")

    # Initialize LLM request audit logger (sends logs to .NET backend database).
    # Install it as the process-wide singleton so transport middleware —
    # which lazy-resolves via ``get_llm_request_logger()`` — picks it up
    # for every chat/embed/vision/tool call in this subprocess.
    request_logger = _init_request_logger()
    if request_logger:
        await request_logger.start_flush_loop()
        from integrations.llm_request_logger import set_llm_request_logger
        set_llm_request_logger(request_logger)

    # Verify LLM connectivity - warn but don't abort
    if llm_healthy and not await _test_llm_connectivity(request_logger=request_logger):
        logger.warning(
            "LLM connectivity test failed but continuing. "
            "Real content extraction may succeed where the trivial test string fails."
        )

    # Resume from previous progress if available (crash recovery)
    progress = _load_incremental_progress(SEED_DATA_DIR)
    completed_fixtures: List[str] = []
    extracted_listings: List[Dict[str, Any]] = []
    extracted_specs: List[Dict[str, Any]] = []
    if progress:
        completed_fixtures = progress.get("completed_fixtures", [])
        extracted_listings = progress.get("listings", [])
        extracted_specs = progress.get("specs", [])
        logger.info(
            f"Resuming from progress: {len(extracted_listings)} listings, "
            f"{len(extracted_specs)} specs already done. "
            f"Skipping {len(completed_fixtures)} completed fixtures."
        )

    # Consult the database for fixtures already seeded in prior runs. The
    # local extraction_progress.json is wiped on every Full Run, but the DB
    # persists across restarts — so without this step an interrupted run
    # re-extracts every listing the DB already has.
    db_skipped = await _mark_db_seeded_as_completed(
        marketplace_fixtures, spec_fixtures, completed_fixtures
    )
    if db_skipped:
        logger.info(
            f"DB-backed resume: {db_skipped} additional fixture(s) already in database "
            f"— skipping LLM re-extraction for them."
        )

    # Stranded-listing replay: progress.json may hold listings that were
    # extracted in a prior run but never delivered as seed_item stream
    # messages (consumer offline, run killed, transport blip). Without this
    # step those listings sit in the JSON forever and never reach the DB.
    # Detection: extracted_listings entries whose source_url is NOT among
    # the DB's known BoatListing.SourceUrl values get re-published via
    # report_fixture_seed_item.
    replayed = await _replay_stranded_listings_to_db(
        extracted_listings, extracted_specs
    )
    if replayed:
        logger.info(
            f"Stranded-listing replay: published {replayed} extracted item(s) "
            f"that had not previously reached the DB."
        )

    # Track failed fixtures so we can report a clear summary at the end
    failed_fixtures: List[str] = []

    # Extract marketplace listings (with retry on failure)
    total_marketplace = sum(1 for s, n, d in marketplace_fixtures if f"{s}/{n}" not in completed_fixtures)
    logger.info(f"Extracting {total_marketplace} marketplace listings...")
    current_idx = 0
    for fixture_idx, (site, name, fixture_dir) in enumerate(marketplace_fixtures):
        fixture_key = f"{site}/{name}"

        # Skip already-completed fixtures (resume support)
        if fixture_key in completed_fixtures:
            logger.info(f"  Skipping already-completed fixture: {fixture_key}")
            continue

        html, metadata = load_fixture(fixture_dir)
        url = metadata.get("url", f"https://{site}.com/listing/{name}")

        # Skip search pages - only extract individual listings
        fixture_type = metadata.get("type", "")
        if fixture_type == "search":
            logger.info(f"  Skipping search page: {fixture_key}")
            continue

        current_idx += 1
        # Structured progress for parent process to parse
        print(f"PROGRESS:marketplace:{current_idx}/{total_marketplace}:{fixture_key}", flush=True)

        # Refresh routes from backend so mid-run config changes apply
        await _refresh_routes_if_needed()

        try:
            data = await _extract_with_retry(
                extract_marketplace_listing,
                fixture_key=fixture_key,
                site=site, name=name, html=html, url=url,
                request_logger=request_logger,
            )
        except BackendUnavailableError:
            logger.error("Backend down — stopping all marketplace extractions.")
            break
        except Exception as e:
            logger.error(
                f"  CRASH in {fixture_key}: {type(e).__name__}: {e}. "
                f"Continuing to next fixture."
            )
            data = None

        if data:
            extracted_listings.append(data)
            completed_fixtures.append(fixture_key)
            _save_incremental_progress(extracted_listings, extracted_specs, SEED_DATA_DIR, completed_fixtures)
            print(f"EXTRACTED:{fixture_key}:listings={len(extracted_listings)}", flush=True)

            # Seed immediately into the database
            try:
                seed_item = _normalize_listing_for_seed(data, len(extracted_listings) - 1)
                from integrations.callback_publisher import get_callback_publisher
                client = get_callback_publisher()
                if client:
                    item_id = await client.report_fixture_seed_item("listing", seed_item)
                    if item_id:
                        logger.info(f"    Seeded listing immediately: ID={item_id}")
            except Exception as seed_err:
                logger.debug(f"    Incremental seed failed (non-fatal): {seed_err}")
        else:
            failed_fixtures.append(fixture_key)
            logger.warning(f"  >> FAILED: {fixture_key} — added to failure list")
            print(f"FAILED:{fixture_key}:failures={len(failed_fixtures)}", flush=True)

    # Extract sailboatdata specs (with retry on failure)
    total_specs = sum(1 for s, n, d in spec_fixtures if f"{s}/{n}" not in completed_fixtures)
    logger.info(f"Extracting {total_specs} sailboatdata specs...")
    spec_idx = 0
    for site, name, fixture_dir in spec_fixtures:
        fixture_key = f"{site}/{name}"

        # Skip already-completed fixtures (resume support)
        if fixture_key in completed_fixtures:
            logger.info(f"  Skipping already-completed fixture: {fixture_key}")
            continue

        html, metadata = load_fixture(fixture_dir)
        url = metadata.get("url", f"https://sailboatdata.com/sailboat/{name}")

        spec_idx += 1
        print(f"PROGRESS:specs:{spec_idx}/{total_specs}:{fixture_key}", flush=True)

        # Refresh routes from backend so mid-run config changes apply
        await _refresh_routes_if_needed()

        try:
            specs = await _extract_with_retry(
                extract_sailboatdata_specs,
                fixture_key=fixture_key,
                name=name, html=html, url=url,
                request_logger=request_logger,
            )
        except BackendUnavailableError:
            logger.error("Backend down — stopping all spec extractions.")
            break
        except Exception as e:
            logger.error(
                f"  CRASH in {fixture_key}: {type(e).__name__}: {e}. "
                f"Continuing to next fixture."
            )
            specs = None

        if specs:
            extracted_specs.append(specs)
            completed_fixtures.append(fixture_key)
            _save_incremental_progress(extracted_listings, extracted_specs, SEED_DATA_DIR, completed_fixtures)
            print(f"EXTRACTED:{fixture_key}:specs={len(extracted_specs)}", flush=True)

            # Seed immediately into the database
            try:
                seed_item = _normalize_spec_for_seed(specs)
                from integrations.callback_publisher import get_callback_publisher
                client = get_callback_publisher()
                if client:
                    item_id = await client.report_fixture_seed_item("model", seed_item)
                    if item_id:
                        logger.info(f"    Seeded model immediately: ID={item_id}")
            except Exception as seed_err:
                logger.debug(f"    Incremental seed failed (non-fatal): {seed_err}")
        else:
            failed_fixtures.append(fixture_key)
            logger.warning(f"  >> FAILED: {fixture_key} — added to failure list")
            print(f"FAILED:{fixture_key}:failures={len(failed_fixtures)}", flush=True)

    # Log clear extraction summary
    total_attempted = len(extracted_listings) + len(extracted_specs) + len(failed_fixtures)
    logger.info(
        f"\n{'=' * 60}\n"
        f"EXTRACTION SUMMARY\n"
        f"{'=' * 60}\n"
        f"  Listings extracted: {len(extracted_listings)}\n"
        f"  Specs extracted:    {len(extracted_specs)}\n"
        f"  Failed:             {len(failed_fixtures)}\n"
        f"  Total attempted:    {total_attempted}\n"
        f"  Success rate:       "
        f"{((total_attempted - len(failed_fixtures)) / total_attempted * 100) if total_attempted > 0 else 0:.0f}%\n"
        + (
            "  Failed fixtures:\n" + "\n".join(f"    - {f}" for f in failed_fixtures) + "\n"
            if failed_fixtures else ""
        )
        + f"{'=' * 60}"
    )

    # Print report
    print_extraction_report(extracted_listings, extracted_specs)

    # Generate seed data JSON (with crash recovery)
    output_path = SEED_DATA_DIR / "extracted_listings.json"
    try:
        await generate_seed_data_json(extracted_listings, extracted_specs, output_path)
    except Exception as e:
        logger.error(f"Seed data generation failed: {e}. Sanitizing data and retrying...")
        try:
            sanitized_listings = _sanitize_listings_for_seed(extracted_listings)
            await generate_seed_data_json(sanitized_listings, extracted_specs, output_path)
            logger.info("Seed data generation succeeded after sanitization")
        except Exception as e2:
            logger.error(
                f"Seed data generation failed even after sanitization: {e2}. "
                f"Raw data preserved in extraction_progress.json "
                f"({len(extracted_listings)} listings, {len(extracted_specs)} specs)"
            )

    # Generate structured pipeline execution report
    try:
        _write_pipeline_report(extracted_listings, extracted_specs, SEED_DATA_DIR)
    except Exception as e:
        logger.warning(f"Pipeline report generation failed (non-fatal): {e}")

    # Also save raw extraction results for debugging
    raw_output = SEED_DATA_DIR / "raw_extraction_results.json"
    raw_data = {
        "listings": extracted_listings,
        "specs": extracted_specs,
        "extracted_at": datetime.now(timezone.utc).isoformat(),
    }
    raw_output.write_text(json.dumps(raw_data, indent=2, default=str), encoding="utf-8")
    logger.info(f"Raw extraction results saved to {raw_output}")

    # Flush any remaining audit log entries before the subprocess exits
    if request_logger:
        try:
            flushed = await request_logger.flush()
            total_logged = getattr(request_logger, '_total_logged', 0)
            total_sent = getattr(request_logger, '_total_sent', 0)
            total_dropped = getattr(request_logger, '_total_dropped', 0)
            logger.info(
                f"LLM audit log summary: {flushed} flushed in final batch, "
                f"{total_logged} logged, {total_sent} sent to backend, "
                f"{total_dropped} dropped"
            )
            if total_logged > 0 and total_sent == 0:
                logger.warning(
                    "All LLM audit logs were logged but NONE sent to backend. "
                    "Check ASPNET_BASE_URL and backend connectivity."
                )
        except Exception as e:
            logger.warning(f"Could not flush LLM request audit logs: {e}")


# Model Comparison Lab mode


async def run_model_lab(args) -> int:
    """Run one source against N models and emit a comparison report.

    Progress stream (stdout tokens parsed by fixture_pipeline_api):
    MODEL_STARTED:<run_id>:<model_id>
    MODEL_EXTRACTED:<run_id>:<model_id>:<completed>/<total>
    MODEL_FAILED:<run_id>:<model_id>:<completed>/<total>
    MODEL_LAB_COMPLETE:<run_id>:<success_count>/<total>
    """
    import asyncio as _asyncio
    import json as _json
    import os as _os
    import time as _time

    if not args.run_id or not args.source_type or not args.source_ref or not args.models:
        logger.error("Model Lab mode requires --run-id, --source-type, --source-ref, --models")
        return 2

    try:
        model_specs = _json.loads(args.models)
        assert isinstance(model_specs, list) and len(model_specs) >= 1
    except Exception as exc:
        logger.error("Invalid --models JSON: %s", exc)
        return 2

    # Load HTML + url from the requested source
    try:
        html, url, source_label = await _load_model_lab_source(args.source_type, args.source_ref)
    except Exception as exc:
        logger.error("Failed to load source %s=%s: %s", args.source_type, args.source_ref, exc)
        return 1

    # Load ground truth from file/stdin/inline/manifest
    ground_truth = _load_model_lab_ground_truth(
        args.ground_truth, args.source_type, args.source_ref,
    )

    from dependency_injection import get_extraction_pipeline
    pipeline = get_extraction_pipeline()
    if pipeline is None:
        logger.error("ExtractionPipeline unavailable")
        return 1

    total_models = len(model_specs)
    completed = {"n": 0}
    lock = _asyncio.Lock()

    async def _run_one(spec: dict) -> dict:
        model_id = spec.get("model_id") or spec.get("modelId") or ""
        provider_id = spec.get("provider_id") or spec.get("providerId")
        server_id = spec.get("server_id") or spec.get("serverId")

        target_type = "LocalServer" if server_id else "CloudProvider"
        pinned_route = {
            "target_type": target_type,
            "server_id": server_id,
            "provider_id": provider_id,
            "model_id": model_id,
        }

        print(f"MODEL_STARTED:{args.run_id}:{model_id}", flush=True)
        start = _time.monotonic()

        try:
            result = await pipeline.extract(
                content=html,
                url=url,
                template_key=args.template_key,
                model_override=model_id,
                pinned_route=pinned_route,
                operation_type_override="model_lab_eval",  # bypasses cache
            )
        except Exception as exc:
            result = None
            error = str(exc)
            error_kind = "pipeline_raised"
        else:
            error = result.error
            error_kind = result.error_kind

        total_ms = int((_time.monotonic() - start) * 1000)

        # Score the extraction (if we got one)
        from extraction_pipeline.scoring import score_extraction
        if result is not None and result.extracted_data:
            score = score_extraction(
                extracted_data=result.extracted_data,
                ground_truth=ground_truth,
                template_key=args.template_key,
            ).to_dict()
        else:
            from extraction_pipeline.scoring import ExtractionScore
            score = ExtractionScore(json_validity=False).to_dict()

        async with lock:
            completed["n"] += 1
            n = completed["n"]
        token = "MODEL_EXTRACTED" if (result is not None and result.success) else "MODEL_FAILED"
        print(f"{token}:{args.run_id}:{model_id}:{n}/{total_models}", flush=True)

        return {
            "model_id": model_id,
            "provider_id": provider_id,
            "server_id": server_id,
            "label": spec.get("label"),
            "success": bool(result and result.success),
            "error": error,
            "error_kind": error_kind,
            "extracted_data": (result.extracted_data if result else None),
            "aggregate_score": score,
            "telemetry": {
                "model_used": result.model_used if result else None,
                "server_url": result.server_url if result else None,
                "prompt_tokens": result.prompt_tokens if result else None,
                "completion_tokens": result.completion_tokens if result else None,
                "latency_ms": total_ms,
                "llm_latency_ms": result.llm_latency_ms if result else None,
                "queue_wait_ms": result.queue_wait_ms if result else None,
                "estimated_cost_usd": result.estimated_cost_usd if result else None,
                "budget_snapshot": result.budget_snapshot if result else None,
            },
            "quality_score": result.quality_score if result else 0.0,
            "raw_llm_response": (result.raw_llm_response if result else None),
        }

    # Group by server_id to avoid counting balancer queue wait as inference.
    # Models sharing a server_id run sequentially within the group; groups
    # run in parallel.
    groups: dict[Any, list[dict]] = {}
    for spec in model_specs:
        key = spec.get("server_id") or spec.get("serverId") or f"cloud-{spec.get('provider_id') or 'x'}-{spec.get('model_id') or 'x'}"
        groups.setdefault(key, []).append(spec)

    warnings_list: list[str] = []
    for key, grp in groups.items():
        if len(grp) > 1 and isinstance(key, int):
            ids = [g.get("model_id") for g in grp]
            warnings_list.append(
                f"Models sharing local server_id={key} will run sequentially: {', '.join(ids)}"
            )

    async def _run_group(grp: list[dict]) -> list[dict]:
        return [await _run_one(s) for s in grp]

    group_futures = [_run_group(grp) for grp in groups.values()]
    nested = await _asyncio.gather(*group_futures)
    results: list[dict] = [item for sub in nested for item in sub]

    # Pick winners per metric
    winners = _pick_model_lab_winners(results)

    report = {
        "run_id": args.run_id,
        "generated_at": _time.strftime("%Y-%m-%dT%H:%M:%SZ", _time.gmtime()),
        "source": {
            "type": args.source_type,
            "ref": args.source_ref,
            "url": url,
            "label": source_label,
            "template_key": args.template_key,
        },
        "ground_truth_present": bool(ground_truth),
        "ground_truth": ground_truth,
        "models_requested": model_specs,
        "results": results,
        "winners": winners,
        "warnings": warnings_list,
    }

    # Write report to disk
    seed_dir = Path(_os.environ.get("SEED_DATA_DIR", str(Path(__file__).resolve().parents[2] / "Data" / "SeedData")))
    seed_dir.mkdir(parents=True, exist_ok=True)
    report_path = seed_dir / f"model_lab_{args.run_id}.json"
    try:
        report_path.write_text(_json.dumps(report, indent=2, default=str))
        logger.info("Wrote Model Lab report: %s", report_path)
    except Exception as exc:
        logger.warning("Failed to write Model Lab report to %s: %s", report_path, exc)

    # POST back to .NET
    await _post_model_lab_report_to_aspnet(report)

    success_count = sum(1 for r in results if r.get("success"))
    print(f"MODEL_LAB_COMPLETE:{args.run_id}:{success_count}/{total_models}", flush=True)
    return 0 if success_count == total_models else 1


async def run_batch_model_lab(args) -> int:
    """Run Model Lab against N fixtures in series within one subprocess.

    Python's fixture pipeline mutex only allows one subprocess at a
    time, so we iterate here rather than spawning N subprocesses from
    the .NET side (which would collide with 409s). Each fixture posts
    its own callback to .NET so downstream consumers see results
    incrementally.
    """
    import argparse as _argparse
    import json as _json

    if not args.models or not args.batch_runs:
        logger.error("Batch Model Lab mode requires --models and --batch-runs")
        return 2

    try:
        entries = _json.loads(args.batch_runs)
        assert isinstance(entries, list) and len(entries) >= 1
    except Exception as exc:
        logger.error("Invalid --batch-runs JSON: %s", exc)
        return 2

    total = len(entries)
    success_count = 0
    failed_count = 0

    for i, entry in enumerate(entries):
        run_id = entry.get("run_id") or entry.get("runId")
        fixture_key = entry.get("fixture_key") or entry.get("fixtureKey")
        if not run_id or not fixture_key:
            logger.warning("Skipping malformed batch entry %d: %s", i, entry)
            failed_count += 1
            continue

        # Build a one-shot Namespace that the existing run_model_lab consumes
        child_args = _argparse.Namespace(
            run_id=run_id,
            source_type="fixture",
            source_ref=fixture_key,
            models=args.models,
            template_key=args.template_key,
            ground_truth=None,
        )

        print(f"BATCH_FIXTURE_STARTED:{args.batch_id}:{i + 1}/{total}:{fixture_key}", flush=True)
        try:
            rc = await run_model_lab(child_args)
            if rc == 0:
                success_count += 1
                print(f"BATCH_FIXTURE_COMPLETE:{args.batch_id}:{i + 1}/{total}:{fixture_key}", flush=True)
            else:
                failed_count += 1
                print(f"BATCH_FIXTURE_FAILED:{args.batch_id}:{i + 1}/{total}:{fixture_key}:rc={rc}", flush=True)
        except Exception as exc:
            logger.exception("Batch child %s failed", fixture_key)
            failed_count += 1
            print(f"BATCH_FIXTURE_FAILED:{args.batch_id}:{i + 1}/{total}:{fixture_key}:{exc}", flush=True)

    print(f"BATCH_MODEL_LAB_COMPLETE:{args.batch_id}:{success_count}/{total}", flush=True)
    return 0 if failed_count == 0 else 1


async def _load_model_lab_source(source_type: str, source_ref: str) -> tuple[str, str, str]:
    """Return (html, url, human_label) for a Model Lab source."""
    if source_type == "fixture":
        if "/" not in source_ref:
            raise ValueError(f"fixture source_ref must be '<site>/<name>', got {source_ref!r}")
        site, name = source_ref.split("/", 1)
        base_dir = Path(__file__).resolve().parents[1] / "tests" / "integration" / "fixtures"
        fixture_dir = base_dir / site / name
        if not fixture_dir.exists():
            raise FileNotFoundError(f"Fixture directory not found: {fixture_dir}")
        from tests.integration.fixture_helpers import load_fixture
        html, meta = load_fixture(fixture_dir)
        url = (meta or {}).get("url") or f"https://{site}/{name}"
        return html, url, f"{site}/{name}"

    if source_type == "capture":
        # Fetch decompressed HTML from .NET backend
        from integrations.aspnet_http_client import get_aspnet_http_client
        client = get_aspnet_http_client()
        if not client:
            raise RuntimeError("ASP.NET client unavailable — cannot fetch capture")
        capture_id = int(source_ref)
        data = await client.get_capture_decompressed_html(capture_id)
        if not data:
            raise RuntimeError(f"Capture {capture_id} has no HTML")
        html = data.get("html") or ""
        url = data.get("url") or f"capture://{capture_id}"
        return html, url, f"capture#{capture_id}"

    raise ValueError(f"Unknown source_type: {source_type!r}")


def _load_model_lab_ground_truth(
    ground_truth_arg: Optional[str],
    source_type: str,
    source_ref: str,
) -> Optional[dict]:
    """Resolve the ground truth dict from the --ground-truth arg."""
    import json as _json
    import sys as _sys

    inline: Optional[dict] = None

    if ground_truth_arg:
        if ground_truth_arg == "-":
            try:
                inline = _json.loads(_sys.stdin.read() or "{}") or None
            except Exception as exc:
                logger.warning("Failed to parse ground truth from stdin: %s", exc)
        elif ground_truth_arg.startswith("@inline:"):
            try:
                inline = _json.loads(ground_truth_arg[len("@inline:"):])
            except Exception as exc:
                logger.warning("Failed to parse inline ground truth: %s", exc)
        else:
            try:
                with open(ground_truth_arg, "r", encoding="utf-8") as fh:
                    inline = _json.load(fh)
            except Exception as exc:
                logger.warning("Failed to read ground truth file %s: %s", ground_truth_arg, exc)

    from extraction_pipeline.scoring import load_ground_truth_for_source
    return load_ground_truth_for_source(
        source_type=source_type,  # type: ignore[arg-type]
        source_ref=source_ref,
        inline_override=inline,
    )


def _pick_model_lab_winners(results: list[dict]) -> dict:
    """Return the best model per metric, skipping failures."""
    successful = [r for r in results if r.get("success")]
    if not successful:
        return {}

    def _metric(r: dict, path: list[str], default: float = 0.0) -> float:
        cur: Any = r
        for p in path:
            cur = (cur or {}).get(p) if isinstance(cur, dict) else None
        return float(cur) if cur is not None else default

    return {
        "accuracy": max(successful, key=lambda r: _metric(r, ["aggregate_score", "weighted_accuracy_pct"]))[ "model_id"],
        "latency": min(successful, key=lambda r: _metric(r, ["telemetry", "latency_ms"], default=1e12))["model_id"],
        "cost": min(successful, key=lambda r: _metric(r, ["telemetry", "estimated_cost_usd"], default=0.0))["model_id"],
        "completeness": max(successful, key=lambda r: _metric(r, ["aggregate_score", "completeness_pct"]))["model_id"],
    }


async def _post_model_lab_report_to_aspnet(report: dict) -> None:
    """POST the comparison report to .NET for persistence."""
    try:
        from integrations.aspnet_http_client import get_aspnet_http_client
        client = get_aspnet_http_client()
        if not client:
            logger.warning("ASP.NET client unavailable — skipping report upload")
            return
        post = getattr(client, "post_model_lab_report", None)
        if post is None:
            logger.warning("aspnet_http_client has no post_model_lab_report — skipping upload")
            return
        # Convert snake_case → camelCase for .NET's binding policy
        payload = _snake_to_camel_keys(report)
        await post(payload)
        logger.info("Model Lab report posted to .NET (run_id=%s)", report.get("run_id"))
    except Exception as exc:
        logger.warning("Failed to post Model Lab report to .NET: %s", exc)


def main():
    parser = argparse.ArgumentParser(
        description="Extract boat data from captured HTML fixtures using LLM",
        formatter_class=argparse.RawDescriptionHelpFormatter,
 epilog="""
 Examples:
 # Extract all fixtures and generate seed data
 python tools/extract_fixtures.py

 # Extract only sailboatdata specs
 python tools/extract_fixtures.py --specs-only

 # Preview what would be extracted
 python tools/extract_fixtures.py --dry-run
 """,
    )
    parser.add_argument("--marketplace-only", action="store_true", help="Only extract marketplace listings")
    parser.add_argument("--specs-only", action="store_true", help="Only extract sailboatdata specifications")
    parser.add_argument("--dry-run", action="store_true", help="Show fixtures without running extraction")

    # Model Lab mode
    parser.add_argument("--mode", choices=["full", "extract-only", "model-lab", "batch-model-lab"], default="full",
                        help="Pipeline mode (default: full)")
    parser.add_argument("--batch-runs", default=None,
                        help="Batch mode: JSON array of {run_id, fixture_key} entries")
    parser.add_argument("--batch-id", type=int, default=None,
                        help="Batch mode: batch identifier (for grouping reports)")
    parser.add_argument("--run-id", default=None, help="Model Lab run UUID (required for model-lab mode)")
    parser.add_argument("--source-type", choices=["capture", "fixture"], default=None,
                        help="Model Lab source type")
    parser.add_argument("--source-ref", default=None,
                        help="Model Lab source reference (capture_id or '<site>/<name>')")
    parser.add_argument("--models", default=None,
                        help="Model Lab models as JSON array of {provider_id, model_id, server_id?, label?}")
    parser.add_argument("--template-key", default="boat_listing",
                        help="Extraction template key (Model Lab mode)")
    parser.add_argument("--ground-truth", default=None,
                        help="Path to JSON file with ground truth, or '-' for stdin, or '@inline:<json>'")

    args = parser.parse_args()
    asyncio.run(async_main(args))


if __name__ == "__main__":
    main()
