"""Generate ``tests/COVERAGE_GAPS.md`` listing every source module
under ``scraper_service/`` that lacks a corresponding test file.

Run from the repo root:
    python3 scraper_service/tests/_tools/find_missing_tests.py

A module ``scraper_service/<dir>/<name>.py`` is considered covered if any
test file under ``scraper_service/tests/`` is named ``test_<name>.py`` or
``<name>_test.py`` (matched by basename only — directory layout under
``tests/`` does not have to mirror the source tree). This is a coarse
proxy; some real test files exercise a module under a different name,
and that's a known false positive of this report.
"""
from __future__ import annotations

import sys
from collections import defaultdict
from pathlib import Path

EXCLUDE_DIRS = {
    "tests",
    "venv",
    ".venv",
    ".venv-ci",
    "__pycache__",
    "logs",
    "data",
    "artifacts",
    "boilerplate",
}
EXCLUDE_NAMES = {"__init__.py", "conftest.py"}


def find_sources(root: Path) -> list[Path]:
    out: list[Path] = []
    for path in root.rglob("*.py"):
        rel = path.relative_to(root)
        if any(part in EXCLUDE_DIRS for part in rel.parts):
            continue
        if path.name in EXCLUDE_NAMES:
            continue
        out.append(path)
    return sorted(out)


def find_test_basenames(tests_dir: Path) -> set[str]:
    names: set[str] = set()
    for path in tests_dir.rglob("*.py"):
        stem = path.stem
        if stem.startswith("test_"):
            names.add(stem[len("test_"):])
        elif stem.endswith("_test"):
            names.add(stem[: -len("_test")])
    return names


def main() -> int:
    repo_root = Path(__file__).resolve().parents[3]
    scraper_root = repo_root / "scraper_service"
    tests_dir = scraper_root / "tests"

    sources = find_sources(scraper_root)
    test_basenames = find_test_basenames(tests_dir)

    grouped: dict[str, list[Path]] = defaultdict(list)
    for src in sources:
        if src.stem not in test_basenames:
            rel = src.relative_to(scraper_root)
            top = rel.parts[0] if len(rel.parts) > 1 else "_root"
            grouped[top].append(rel)

    total_sources = len(sources)
    total_missing = sum(len(v) for v in grouped.values())
    covered = total_sources - total_missing
    pct = (covered / total_sources * 100.0) if total_sources else 0.0

    out_lines: list[str] = [
        "# scraper_service coverage gaps",
        "",
        "Source modules under `scraper_service/` (excluding `tests/`, venvs,",
        "`__init__.py`, and `conftest.py`) that have no matching",
        "`test_<basename>.py` or `<basename>_test.py` anywhere under `tests/`.",
        "",
        "Regenerate via:",
        "",
        "    python3 scraper_service/tests/_tools/find_missing_tests.py",
        "",
        f"## Summary",
        "",
        f"- Total source modules: {total_sources}",
        f"- Modules with a same-name test file: {covered}",
        f"- Modules without a same-name test file: {total_missing}",
        f"- Coverage (by name-match heuristic): {pct:.1f}%",
        "",
        f"## Total: {total_missing} modules without tests",
        "",
    ]

    for top in sorted(grouped):
        items = sorted(grouped[top])
        out_lines.append(f"### {top}/ — {len(items)} missing")
        out_lines.append("")
        for rel in items:
            out_lines.append(f"- `{rel}`")
        out_lines.append("")

    out_path = tests_dir / "COVERAGE_GAPS.md"
    out_path.write_text("\n".join(out_lines), encoding="utf-8")
    print(f"wrote {out_path}", file=sys.stderr)
    print(
        f"sources={total_sources} covered={covered} missing={total_missing} "
        f"pct={pct:.1f}",
        file=sys.stderr,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
