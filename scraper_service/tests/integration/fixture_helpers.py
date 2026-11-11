"""
Shared fixture discovery and loading helpers for integration tests and tools.

Eliminates the 3-copy duplication of discover_fixtures() and load_fixture() that
existed across extract_fixtures.py, test_fixture_extraction.py, and conftest.py.
"""

import json
import logging
from pathlib import Path
from typing import Any, Dict, List, Optional, Set, Tuple

logger = logging.getLogger(__name__)

# Default fixtures directory (can be overridden by passing a different base_dir)
FIXTURES_DIR = Path(__file__).parent / "fixtures"


def discover_fixtures(
    site_filter: Optional[Set[str]] = None,
    base_dir: Optional[Path] = None,
    ignore_archived: bool = True,
) -> List[Tuple[str, str, Path]]:
    """Discover all fixture directories containing page.html.

    Args:
        site_filter: Optional set of site names to include (e.g. {"yachtworld", "boattrader"}).
                     If None, all sites are included.
        base_dir: Override the default fixtures directory.
        ignore_archived: When True (default), the ``archived/`` subtree is
            skipped so promoted-then-invalidated fixtures don't show up in
            normal extraction / test runs. Pass False for historical replay
            / regression testing against archived captures.

    Returns:
        List of (site, name, fixture_dir) tuples, sorted by site then name.
    """
    fixtures_dir = base_dir or FIXTURES_DIR
    fixtures: List[Tuple[str, str, Path]] = []

    if not fixtures_dir.exists():
        return fixtures

    for site_dir in sorted(fixtures_dir.iterdir()):
        if not site_dir.is_dir() or site_dir.name.startswith(".") or site_dir.name == "__pycache__":
            continue
        if site_dir.name == "archived" and ignore_archived:
            continue
        if site_filter and site_dir.name not in site_filter:
            continue
        for fixture_dir in sorted(site_dir.iterdir()):
            if not fixture_dir.is_dir():
                continue
            if (fixture_dir / "page.html").exists():
                fixtures.append((site_dir.name, fixture_dir.name, fixture_dir))

    return fixtures


def load_fixture(fixture_dir: Path) -> Tuple[str, Dict[str, Any]]:
    """Load HTML and metadata from a fixture directory.

    Args:
        fixture_dir: Path to the fixture directory (must contain page.html).

    Returns:
        Tuple of (html_content, metadata_dict). metadata_dict is empty if
        metadata.json doesn't exist.
    """
    html_path = fixture_dir / "page.html"
    metadata_path = fixture_dir / "metadata.json"

    html = html_path.read_text(encoding="utf-8")
    metadata: Dict[str, Any] = {}
    if metadata_path.exists():
        metadata = json.loads(metadata_path.read_text(encoding="utf-8"))

    return html, metadata
