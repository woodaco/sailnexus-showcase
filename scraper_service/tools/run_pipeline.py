#!/usr/bin/env python3
"""
Full Pipeline Runner - Captures fixtures and extracts seed data in one command.

This orchestrates the complete flow:
 1. Capture HTML fixtures from live sites (requires FlareSolverr)
 2. Extract structured data from fixtures (requires a local LLM server)
 3. Generate seed data JSON for BoatSeeder.cs

Usage:
 # Run the full pipeline (capture + extract)
 python tools/run_pipeline.py

 # Skip capture, only extract (if fixtures already captured)
 python tools/run_pipeline.py --extract-only

 # Skip extraction, only capture (if LLM server not available)
 python tools/run_pipeline.py --capture-only

 # Show status of all fixtures
 python tools/run_pipeline.py --status

Prerequisites:
 Capture: FlareSolverr running on localhost:8191
 Extract: Local LLM server running (see defaults.py DEFAULT_LLM_URL for port)
"""

import argparse
import json
import logging
import subprocess
import sys
from pathlib import Path

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s [%(levelname)s] %(message)s",
    datefmt="%H:%M:%S",
)
logger = logging.getLogger(__name__)

TOOLS_DIR = Path(__file__).parent
SCRAPER_ROOT = TOOLS_DIR.parent
sys.path.insert(0, str(SCRAPER_ROOT))
FIXTURES_DIR = SCRAPER_ROOT / "tests" / "integration" / "fixtures"
SEED_DATA_DIR = SCRAPER_ROOT.parent / "Data" / "SeedData"
MANIFEST_PATH = TOOLS_DIR / "capture_manifest.json"

from defaults import DEFAULT_LLM_URL


def show_status():
    """Show current status of fixtures and seed data."""
    print("\n" + "=" * 70)
    print("PIPELINE STATUS")
    print("=" * 70)

    # Check fixtures
    fixture_count = 0
    if FIXTURES_DIR.exists():
        for site_dir in sorted(FIXTURES_DIR.iterdir()):
            if not site_dir.is_dir() or site_dir.name.startswith(".") or site_dir.name == "__pycache__":
                continue
            for fixture_dir in sorted(site_dir.iterdir()):
                if fixture_dir.is_dir() and (fixture_dir / "page.html").exists():
                    html_size = (fixture_dir / "page.html").stat().st_size
                    meta_path = fixture_dir / "metadata.json"
                    captured_at = "unknown"
                    if meta_path.exists():
                        meta = json.loads(meta_path.read_text())
                        captured_at = meta.get("captured_at", "unknown")[:10]
                    print(f"  FIXTURE: {site_dir.name}/{fixture_dir.name:30s} {html_size:>10,} bytes  {captured_at}")
                    fixture_count += 1

    if fixture_count == 0:
        print("  No fixtures captured yet.")
        print("  Run: python tools/run_pipeline.py --capture-only")
    else:
        print(f"\n  Total: {fixture_count} fixtures captured")

    # Check seed data
    seed_path = SEED_DATA_DIR / "extracted_listings.json"
    if seed_path.exists():
        seed_data = json.loads(seed_path.read_text())
        listings = seed_data.get("listings", [])
        models = seed_data.get("boatModels", [])
        generated = seed_data.get("generatedAt", "unknown")[:19]
        print(f"\n  SEED DATA: {seed_path}")
        print(f"    Generated: {generated}")
        print(f"    Listings:  {len(listings)}")
        print(f"    Models:    {len(models)}")
    else:
        print("\n  No seed data generated yet.")
        print("  Run: python tools/run_pipeline.py --extract-only")

    # Check services
    print("\n--- Service Status ---")

    import httpx

    # Solver (FlareSolverr / Byparr) — probe root GET, not sessions.list
    # (Byparr 500s on sessions.list; its root 301-redirects to /docs).
    try:
        resp = httpx.get(
            "http://localhost:8191/",
            follow_redirects=True,
            timeout=httpx.Timeout(connect=3.0, read=3.0, write=3.0, pool=3.0),
        )
        if resp.status_code < 500:
            print("  Solver:       RUNNING (ready for capture)")
        else:
            print(f"  Solver:       ERROR (HTTP {resp.status_code})")
    except Exception:
        print("  Solver:       NOT RUNNING (start with: docker run -d --name byparr -p 8191:8191 ghcr.io/thephaseless/byparr:latest)")

    # Local LLM server
    try:
        resp = httpx.get(
            f"{DEFAULT_LLM_URL}/v1/models",
            timeout=httpx.Timeout(connect=3.0, read=3.0, write=3.0, pool=3.0),
        )
        if resp.status_code == 200:
            models = resp.json().get("data", [])
            if models:
                names = [m.get("id", "?") for m in models[:3]]
                print(f"  LLM Server:   RUNNING with {len(models)} model(s): {names} (ready for extraction)")
            else:
                print("  LLM Server:   RUNNING but NO MODELS (load a model in your LLM server)")
        else:
            print("  LLM Server:   ERROR")
    except Exception:
        print("  LLM Server:   NOT RUNNING (start your local LLM server)")

    print("=" * 70 + "\n")


def run_capture():
    """Run the capture tool."""
    logger.info("=" * 60)
    logger.info("STEP 1: Capturing HTML fixtures from live sites...")
    logger.info("=" * 60)

    result = subprocess.run(
        [sys.executable, str(TOOLS_DIR / "capture_fixture.py"), "--manifest", str(MANIFEST_PATH)],
        cwd=str(SCRAPER_ROOT),
    )
    if result.returncode != 0:
        logger.error("Capture step failed!")
        return False

    logger.info("Capture complete.\n")
    return True


def run_extraction():
    """Run the extraction tool."""
    logger.info("=" * 60)
    logger.info("STEP 2: Extracting structured data from fixtures...")
    logger.info("=" * 60)

    result = subprocess.run(
        [sys.executable, str(TOOLS_DIR / "extract_fixtures.py")],
        cwd=str(SCRAPER_ROOT),
    )
    if result.returncode != 0:
        logger.error("Extraction step failed!")
        return False

    logger.info("Extraction complete.\n")
    return True


def main():
    parser = argparse.ArgumentParser(
        description="Run the complete fixture capture + extraction pipeline",
        formatter_class=argparse.RawDescriptionHelpFormatter,
 epilog="""
 Examples:
 python tools/run_pipeline.py # Full pipeline: capture + extract
 python tools/run_pipeline.py --capture-only # Only capture (needs FlareSolverr)
 python tools/run_pipeline.py --extract-only # Only extract (needs LLM server)
 python tools/run_pipeline.py --status # Show current status
 """,
    )
    parser.add_argument("--capture-only", action="store_true", help="Only run capture step")
    parser.add_argument("--extract-only", action="store_true", help="Only run extraction step")
    parser.add_argument("--status", action="store_true", help="Show pipeline status")

    args = parser.parse_args()

    if args.status:
        show_status()
        return

    if args.capture_only:
        success = run_capture()
        sys.exit(0 if success else 1)

    if args.extract_only:
        success = run_extraction()
        sys.exit(0 if success else 1)

    # Full pipeline
    logger.info("Running full pipeline: capture -> extract -> seed data\n")

    if not run_capture():
        sys.exit(1)

    if not run_extraction():
        sys.exit(1)

    # Show final status
    seed_path = SEED_DATA_DIR / "extracted_listings.json"
    if seed_path.exists():
        seed_data = json.loads(seed_path.read_text())
        listings = len(seed_data.get("listings", []))
        models = len(seed_data.get("boatModels", []))
        logger.info("=" * 60)
        logger.info("PIPELINE COMPLETE")
        logger.info(f"  Seed data: {seed_path}")
        logger.info(f"  {listings} listings, {models} boat models")
        logger.info("  Restart the .NET backend to load the new seed data.")
        logger.info("=" * 60)
    else:
        logger.warning("Pipeline complete but no seed data was generated.")
        logger.warning("This likely means no individual listing fixtures were captured.")
        logger.warning("Add listing URLs to tools/capture_manifest.json and re-run.")


if __name__ == "__main__":
    main()
