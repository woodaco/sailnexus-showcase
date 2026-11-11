#!/usr/bin/env python3
"""
Fixture Capture Tool - Captures complete page snapshots for extraction testing.

Uses the production AntiBotFetcher pipeline to fetch pages (the same code path
as PageNavigator.fetch_page_content), then saves the expanded HTML as a fixture.

Pipeline:
 1. AntiBotFetcher.fetch(url, strategy="auto") -- adaptive routing, same as production
 2. expand_all_content(html) -- static HTML expansion, same as production
 3. validate + save to fixtures/{site}/{name}/

The curated listing URLs and ground truth data live in capture_manifest.json.
URLs are manually selected by browsing marketplace sites and recording the
exact data visible on each listing page.

Usage:
 # Capture a single listing
 python tools/capture_fixture.py --url "https://sailboatdata.com/sailboat/catalina-27" --site sailboatdata --name "catalina-27"

 # Capture all pages from the manifest (the primary workflow)
 python tools/capture_fixture.py --manifest tools/capture_manifest.json

 # Recapture all existing fixtures (refresh stale HTML)
 python tools/capture_fixture.py --refresh

 # List all captured fixtures
 python tools/capture_fixture.py --list

Prerequisites:
 - FlareSolverr running (REQUIRED for protected marketplace sites):
 docker run -d --name flaresolverr -p 8191:8191 ghcr.io/flaresolverr/flaresolverr:v3.3.21
"""

import argparse
import asyncio
import json
import logging
import os
import sys
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional

# Add scraper_service root to path
SCRAPER_ROOT = Path(__file__).parent.parent
sys.path.insert(0, str(SCRAPER_ROOT))

# Load real .env files so we have the actual API key and other secrets
from dotenv import load_dotenv
load_dotenv(SCRAPER_ROOT / ".env")
load_dotenv(SCRAPER_ROOT.parent / ".env")

# Set test mode BEFORE importing scraper modules (allows startup without .NET backend)
os.environ["PYTHON_TEST_MODE"] = "true"
if not os.environ.get("ASPNET_BASE_URL"):
    from defaults import DEFAULT_BACKEND_URL
    os.environ["ASPNET_BASE_URL"] = DEFAULT_BACKEND_URL

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s [%(levelname)s] %(message)s",
    datefmt="%H:%M:%S",
)
logger = logging.getLogger(__name__)

# Constants
FIXTURES_DIR = SCRAPER_ROOT / "tests" / "integration" / "fixtures"
CAPTURE_TOOL_VERSION = "4.0"
MIN_DOMAIN_DELAY = 2.0  # seconds between requests to same domain (politeness)

# All marketplace domains that need FlareSolverr bypass.
# Supplements test-mode defaults which only include yachtworld.com and boats.com.
_PROTECTED_MARKETPLACE_DOMAINS = {
    "boattrader.com": "cloudflare",
    "sailboatlistings.com": "geo_block",
    "yachtworld.com": "cloudflare",
    "boats.com": "cloudflare",
}


async def capture_single_page(
    url: str,
    site: str,
    name: str,
    fetcher,
    notes: str = "",
    last_request_time: Optional[Dict[str, float]] = None,
    ground_truth: Optional[Dict[str, Any]] = None,
) -> Optional[Dict[str, Any]]:
    """Capture a single page using the production AntiBotFetcher pipeline.

    Pipeline:
    1. AntiBotFetcher.fetch(url) -- same code path as PageNavigator
    2. expand_all_content(html) -- same as production
    3. Validate + save

    Returns metadata dict on success, None on failure.
    """
    from utils.html_expander import expand_all_content
    from utils.fixture_file_writer import validate_captured_html, save_fixture_files
    from integrations.anti_bot.fetcher import FetchStrategy

    if last_request_time is None:
        last_request_time = {}

    # Politeness delay per domain
    domain = site
    now = time.time()
    if domain in last_request_time:
        elapsed = now - last_request_time[domain]
        if elapsed < MIN_DOMAIN_DELAY:
            delay = MIN_DOMAIN_DELAY - elapsed
            logger.info(f"  Rate limiting: waiting {delay:.1f}s for {domain}")
            await asyncio.sleep(delay)
    last_request_time[domain] = time.time()

    # Create fixture directory
    fixture_dir = FIXTURES_DIR / site / name

    logger.info(f"  Fetching: {url}")

    # Step 1: Fetch via AntiBotFetcher (SAME code path as production)
    fetch_result = await fetcher.fetch(url, strategy=FetchStrategy.AUTO)

    if not fetch_result.success:
        logger.error(
            f"  FAILED: AntiBotFetcher returned {fetch_result.classification.value} "
            f"(strategy={fetch_result.strategy_used}, error={fetch_result.error})"
        )
        return None

    html = fetch_result.html
    if not html or len(html) < 500:
        logger.error(f"  FAILED: HTML too short ({len(html) if html else 0} bytes)")
        return None

    # Step 2: Phase 2 browser JS interaction (SAME as production PageNavigator)
    # Clicks Show More buttons, scrolls for lazy loading, expands accordions.
    # Only runs when FlareSolverr was used (reuses cookies/UA for Cloudflare continuity).
    if fetch_result.strategy_used in ("flaresolverr", "flaresolverr_with_proxy"):
        try:
            from utils.browser_interaction import expand_page_with_browser
            phase2_html, phase2_ok = await expand_page_with_browser(
                url=url, fetch_result=fetch_result,
            )
            if phase2_ok:
                html = phase2_html
        except Exception as e:
            logger.warning(f"  Phase 2 JS interaction failed (using FlareSolverr HTML): {e}")

    # Step 3: Static HTML expansion — safety net for anything Phase 2 missed
    html, expansion_count = expand_all_content(html)

    # Step 4: Validate
    validation = validate_captured_html(html, site, ground_truth)
    if validation["warnings"]:
        for w in validation["warnings"]:
            logger.warning(f"  VALIDATION: {w}")
    if not validation["valid"]:
        logger.warning("  WARNING: Page appears to be an error/block page")

    # Step 5: Save using shared utility
    metadata = save_fixture_files(
        fixture_dir=fixture_dir,
        html=html,
        url=url,
        site=site,
        name=name,
        capture_method="auto",
        capture_tool_version=CAPTURE_TOOL_VERSION,
        http_status=fetch_result.status_code,
        expansion_count=expansion_count,
        validation=validation,
        notes=notes,
        fetch_strategy_used=fetch_result.strategy_used,
        fetch_attempts=fetch_result.attempts,
        fetch_response_time_ms=fetch_result.response_time_ms,
    )
    return metadata


def update_fixtures_manifest(all_metadata: List[Dict[str, Any]]):
    """Update the fixtures manifest.json with all captured fixtures."""
    manifest = {
        "version": "1.0",
        "description": "Auto-generated index of captured page fixtures for extraction testing",
        "last_updated": datetime.now(timezone.utc).isoformat(),
        "fixtures": {},
    }
    for meta in all_metadata:
        site = meta["site"]
        name = meta["name"]
        if site not in manifest["fixtures"]:
            manifest["fixtures"][site] = {}
        manifest["fixtures"][site][name] = {
            "url": meta["url"],
            "captured_at": meta["captured_at"],
            "html_size_bytes": meta["html_size_bytes"],
            "page_title": meta.get("page_title", ""),
            "notes": meta.get("notes", ""),
        }

    manifest_path = FIXTURES_DIR / "manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    logger.info(f"Updated fixtures manifest: {len(all_metadata)} fixture(s)")


def load_existing_manifest() -> List[Dict[str, Any]]:
    """Load metadata from all existing fixture directories.

    Skips the ``archived/`` subtree so refresh/list operations never try to
    re-fetch a URL that is guaranteed dead.
    """
    all_metadata = []
    if not FIXTURES_DIR.exists():
        return all_metadata
    for site_dir in sorted(FIXTURES_DIR.iterdir()):
        if not site_dir.is_dir() or site_dir.name.startswith("."):
            continue
        if site_dir.name in ("__pycache__", "archived"):
            continue
        for fixture_dir in sorted(site_dir.iterdir()):
            if not fixture_dir.is_dir():
                continue
            metadata_path = fixture_dir / "metadata.json"
            if metadata_path.exists():
                try:
                    meta = json.loads(metadata_path.read_text(encoding="utf-8"))
                    all_metadata.append(meta)
                except (json.JSONDecodeError, OSError) as e:
                    logger.warning(f"Failed to read {metadata_path}: {e}")
    return all_metadata


def list_fixtures():
    """List all captured fixtures."""
    all_metadata = load_existing_manifest()
    if not all_metadata:
        print("No fixtures captured yet.")
        print("Run: python tools/capture_fixture.py --manifest tools/capture_manifest.json")
        return

    print(f"\nCaptured Fixtures ({len(all_metadata)} total):")
    print("-" * 80)
    current_site = None
    for meta in sorted(all_metadata, key=lambda m: (m.get("site", ""), m.get("name", ""))):
        site = meta.get("site", "unknown")
        if site != current_site:
            current_site = site
            print(f"\n  {site}/")
        name = meta.get("name", "unknown")
        size = meta.get("html_size_bytes", 0)
        title = meta.get("page_title", "")[:50]
        captured = meta.get("captured_at", "unknown")[:10]
        print(f"    {name:30s} {size:>10,} bytes  {captured}  {title}")
    print()


async def capture_from_manifest(manifest_path: str, fetcher):
    """Capture all pages from a manifest file."""
    path = Path(manifest_path)
    if not path.exists():
        logger.error(f"Manifest file not found: {manifest_path}")
        sys.exit(1)

    manifest = json.loads(path.read_text(encoding="utf-8"))
    sites = manifest.get("sites", {})

    total = sum(len(s.get("listings", [])) for s in sites.values())
    logger.info(f"Capturing {total} page(s) from {len(sites)} site(s)")

    last_request_time: Dict[str, float] = {}
    all_metadata = load_existing_manifest()
    existing_keys = {(m["site"], m["name"]) for m in all_metadata}

    captured_count = 0
    skipped_count = 0
    failed_count = 0

    for site_name, site_info in sites.items():
        domain = site_info.get("domain", site_name)
        listings = site_info.get("listings", [])
        logger.info(f"\n--- {site_name} ({domain}) ---")

        for listing in listings:
            url = listing["url"]
            name = listing["name"]
            notes = listing.get("notes", "")

            # Skip if already captured
            if (site_name, name) in existing_keys:
                logger.info(f"  SKIP (already captured): {site_name}/{name}")
                skipped_count += 1
                continue

            meta = await capture_single_page(
                url=url,
                site=site_name,
                name=name,
                fetcher=fetcher,
                notes=notes,
                last_request_time=last_request_time,
                ground_truth=listing.get("ground_truth"),
            )
            if meta:
                all_metadata.append(meta)
                captured_count += 1
            else:
                failed_count += 1

    update_fixtures_manifest(all_metadata)
    logger.info(f"\nCapture complete: {captured_count} captured, {skipped_count} skipped, {failed_count} failed")


async def refresh_all_fixtures(fetcher):
    """Recapture all existing fixtures."""
    all_metadata = load_existing_manifest()
    if not all_metadata:
        logger.info("No existing fixtures to refresh.")
        return

    logger.info(f"Refreshing {len(all_metadata)} fixture(s)")
    last_request_time: Dict[str, float] = {}
    refreshed = []

    for meta in all_metadata:
        url = meta["url"]
        site = meta["site"]
        name = meta["name"]
        notes = meta.get("notes", "")

        new_meta = await capture_single_page(
            url=url,
            site=site,
            name=name,
            fetcher=fetcher,
            notes=notes,
            last_request_time=last_request_time,
        )
        if new_meta:
            refreshed.append(new_meta)
        else:
            refreshed.append(meta)
            logger.warning(f"  Refresh failed for {site}/{name}, keeping old fixture")

    update_fixtures_manifest(refreshed)
    logger.info(f"Refresh complete: {len(refreshed)} fixture(s)")


async def capture_single(url: str, site: str, name: str, fetcher):
    """Capture a single URL."""
    meta = await capture_single_page(url=url, site=site, name=name, fetcher=fetcher)
    if meta:
        all_metadata = load_existing_manifest()
        all_metadata = [m for m in all_metadata if not (m["site"] == site and m["name"] == name)]
        all_metadata.append(meta)
        update_fixtures_manifest(all_metadata)
    else:
        logger.error("Capture failed.")
        sys.exit(1)


async def async_main(args):
    """Async entry point."""
    import os

    from config import get_config_loader
    from config.test_fixtures import build_test_mode_payload
    from integrations.anti_bot import get_global_fetcher

    # Initialize the ConfigLoader. If running standalone without a
    # backend, fall back to the test-mode fixtures and patch a few fields.
    logger.info("Initializing ConfigLoader for fixture capture...")
    loader = get_config_loader()
    try:
        await loader.startup_load(max_retries=2)
    except Exception as e:
        logger.warning(
            f"Backend unreachable ({e}) — using test-mode fixtures with "
            f"flaresolverr enabled for the capture tool."
        )
        os.environ["PYTHON_TEST_MODE"] = "true"
        snapshot = build_test_mode_payload()
        snapshot = snapshot.model_copy(update={
            "service_urls": snapshot.service_urls.model_copy(update={
                "flaresolverr_enabled": True,
                "read_timeout_seconds": 90,
            }),
        })
        loader._snapshot = snapshot

    if args.list:
        list_fixtures()
        return

    # Supplement protected_domains — test-mode defaults only include
    # yachtworld.com and boats.com; marketplace sites like boattrader.com
    # and sailboatlistings.com are missing, which would cause the fetcher
    # to waste time trying direct HTTP before falling through to FlareSolverr.
    from config import get_config
    ab_config = get_config().anti_bot
    for domain, protection in _PROTECTED_MARKETPLACE_DOMAINS.items():
        if domain not in ab_config.protected_domains:
            ab_config.protected_domains[domain] = protection

    # Build AntiBotFetcher — same component production uses
    logger.info("Building AntiBotFetcher...")
    fetcher = await get_global_fetcher()

    # FlareSolverr health check
    try:
        fs_ok = await fetcher.health_check()
    except Exception:
        fs_ok = False
    if fs_ok:
        logger.info("FlareSolverr is running — Cloudflare bypass available")
    else:
        logger.warning(
            "FlareSolverr is NOT running. Protected sites will fail. Start it with:\n"
            "  docker run -d --name flaresolverr -p 8191:8191 "
            "ghcr.io/flaresolverr/flaresolverr:v3.3.21"
        )

    if args.refresh:
        await refresh_all_fixtures(fetcher)
    elif args.manifest:
        await capture_from_manifest(args.manifest, fetcher)
    elif args.url:
        if not args.site or not args.name:
            logger.error("--site and --name are required when using --url")
            sys.exit(1)
        await capture_single(args.url, args.site, args.name, fetcher)
    else:
        logger.error("Specify --url, --manifest, --refresh, or --list")
        sys.exit(1)


def main():
    parser = argparse.ArgumentParser(
        description="Capture web pages as permanent test fixtures via AntiBotFetcher",
        formatter_class=argparse.RawDescriptionHelpFormatter,
 epilog="""
 Examples:
 # Capture a single page
 python tools/capture_fixture.py --url "https://sailboatdata.com/sailboat/catalina-27" --site sailboatdata --name catalina-27

 # Capture all pages from the manifest
 python tools/capture_fixture.py --manifest tools/capture_manifest.json

 # Refresh all existing fixtures
 python tools/capture_fixture.py --refresh

 # List captured fixtures
 python tools/capture_fixture.py --list
 """,
    )
    parser.add_argument("--url", help="URL to capture")
    parser.add_argument("--site", help="Site name (yachtworld, boattrader, sailboatlistings, sailboatdata)")
    parser.add_argument("--name", help="Fixture name (e.g., beneteau-oceanis-45)")
    parser.add_argument("--manifest", help="Path to manifest JSON file for batch capture")
    parser.add_argument("--refresh", action="store_true", help="Recapture all existing fixtures")
    parser.add_argument("--list", action="store_true", help="List all captured fixtures")

    args = parser.parse_args()

    if not any([args.url, args.manifest, args.refresh, args.list]):
        parser.print_help()
        sys.exit(1)

    asyncio.run(async_main(args))


if __name__ == "__main__":
    main()
