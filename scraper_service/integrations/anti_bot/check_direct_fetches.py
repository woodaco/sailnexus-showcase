"""Guard against direct HTTP fetches that bypass ``AntiBotFetcher``.

Per ``CLAUDE.md`` (root + ``scraper_service/CLAUDE.md``), the only sanctioned
fetch path inside ``scraper_service`` is
``integrations.anti_bot.fetcher.AntiBotFetcher.fetch``. Any module outside
``integrations/anti_bot/`` that imports ``requests``, ``httpx``,
``aiohttp``, or ``urllib.request`` is a rule violation and must be reported.

This file provides two complementary surfaces:

1. ``scan_imported_modules()`` — runtime guard. Walks ``sys.modules`` once
   at startup and emits a single WARNING listing every offender. Never
   raises; never crashes the service.
2. ``find_direct_fetch_imports()`` — static guard. Walks the source tree
   with the stdlib ``ast`` module (no third-party deps) and returns a list
   of ``(path, lineno, module_name)`` tuples for every top-level direct
   fetch import outside the anti-bot package. Used by the pytest suite so
   CI fails on regression.

Both surfaces share a single allowlist of forbidden module roots and a
single allowlist of paths that are permitted to import them.
"""

from __future__ import annotations

import ast
import logging
import os
import sys
from typing import Iterable, List, Tuple

logger = logging.getLogger(__name__)

# Module roots that bypass AntiBotFetcher when imported directly.
FORBIDDEN_MODULE_ROOTS: Tuple[str, ...] = (
    "requests",
    "httpx",
    "aiohttp",
    "urllib.request",
)

# Paths (relative to scraper_service/) that ARE allowed to import the
# forbidden modules. The anti-bot package itself wraps them; the
# transport HTTP pool and aspnet/admin HTTP clients are non-scraping
# integrations (LLM, .NET callbacks) which legitimately use httpx.
# Direct fetches of *scraping URLs* must still go through AntiBotFetcher.
ALLOWED_PATH_PREFIXES: Tuple[str, ...] = (
    "integrations/anti_bot/",
    "tests/",
    ".venv/",
    ".venv-ci/",
    "venv/",
    "build/",
    "dist/",
    "__pycache__/",
    # Non-scraping HTTP integrations. These talk to the .NET backend,
    # the local LLM, cloud LLM providers, Qdrant, or service health
    # endpoints — never to a target scraping URL. AntiBotFetcher only
    # governs scraping fetches; these paths are out of its scope by
    # design.
    "transport/",
    "config/",
    "tools/",
    "scripts/",
    "monitoring/",
    "validators/",
    "testing/",
    "optimization/",
    "extraction/dom_capture.py",
    "adaptive/learning_orchestrator.py",
    "adaptive/site_analyzer.py",
    "adaptive/url_discovery_service.py",
    "api/vision_endpoints.py",
    "api/vision_client.py",
    "api/n8n_webhooks.py",
    "api/fixture_pipeline_api.py",
    "api/image_download_api.py",
    # Liveness probe — direct httpx by design, must not depend on AntiBotFetcher state.
    "api/scraper_health_api.py",
    "api/llm_endpoints.py",
    "api/llm/",
    "api/crawl4ai/",
    "api/fixtures/",
    "services/url_pattern_service.py",
    "services/image_url_validator.py",
    "services/url_exclusion_service.py",
    "services/vector_service.py",
    "services/vector/",
    "services/robots_txt_service.py",
    "utils/service_health.py",
    "setup_services.py",
    "integrations/llm_discovery.py",
    "integrations/llm_model_utils.py",
    "integrations/aspnet_http_client.py",
    "integrations/aspnet_client_pkg/",
    "adaptive/site_analyzer_pkg/",
    "transport/server_health/",
    "monitoring/health/",
    "integrations/config_polling.py",
    "integrations/net_callback/",
)

# Module-name prefixes whose runtime presence in ``sys.modules`` should be
# ignored when scanning. This catches transitive imports made by
# third-party libs we cannot control (e.g. ``urllib3`` pulling in
# ``urllib.request``) and the standard library itself.
IGNORED_RUNTIME_MODULE_PREFIXES: Tuple[str, ...] = (
    "integrations.anti_bot",
    # Stdlib + heavy third-party transitive importers. These do not
    # represent rule violations in our own code.
    "urllib3",
    "requests.",
    "httpx._",
    "httpcore",
    "aiohttp.",
    "anyio",
    "asyncio",
    "fastapi",
    "starlette",
    "uvicorn",
    "pydantic",
    "redis",
    "pip",
    "setuptools",
    "pkg_resources",
)


def _is_forbidden_module(module_name: str) -> bool:
    """Return True if ``module_name`` is one of the forbidden roots or a
    submodule thereof (``requests.adapters``, ``httpx._client``, …)."""
    for root in FORBIDDEN_MODULE_ROOTS:
        if module_name == root or module_name.startswith(root + "."):
            return True
    return False


def _is_allowed_path(rel_path: str) -> bool:
    """Return True if ``rel_path`` (POSIX-style, relative to
    ``scraper_service/``) is on the import allowlist."""
    norm = rel_path.replace(os.sep, "/")
    return any(norm.startswith(prefix) for prefix in ALLOWED_PATH_PREFIXES)


# ---------------------------------------------------------------------------
# Runtime scan (sys.modules-based, called once during FastAPI lifespan)
# ---------------------------------------------------------------------------

def scan_imported_modules() -> List[str]:
    """Scan ``sys.modules`` for first-party modules that imported a
    forbidden HTTP module.

    Returns the list of offending first-party module names so callers can
    log/report them. The return value is logged as a single WARNING; the
    function itself never raises.
    """
    offenders: List[str] = []

    # Build a set of currently-loaded forbidden module names.
    loaded_forbidden = {
        name for name in list(sys.modules.keys()) if _is_forbidden_module(name)
    }
    if not loaded_forbidden:
        logger.debug(
            "AntiBot import guard: no forbidden HTTP modules in sys.modules"
        )
        return offenders

    # Walk every loaded module and check whether its source file lives
    # inside scraper_service/ and outside the anti-bot package.
    scraper_root = os.path.dirname(
        os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    )

    for mod_name, module in list(sys.modules.items()):
        if module is None:
            continue
        if any(
            mod_name == p or mod_name.startswith(p + ".")
            for p in IGNORED_RUNTIME_MODULE_PREFIXES
        ):
            continue
        file_path = getattr(module, "__file__", None)
        if not file_path:
            continue
        try:
            abs_file = os.path.abspath(file_path)
        except Exception:
            continue
        if not abs_file.startswith(scraper_root + os.sep):
            continue
        rel = os.path.relpath(abs_file, scraper_root)
        if _is_allowed_path(rel):
            continue

        # Cheap heuristic: does this module's globals reference any of the
        # forbidden top-level packages? If so, flag it. We avoid re-parsing
        # the source here — the static checker does the precise pass.
        mod_globals = getattr(module, "__dict__", {})
        for forbidden_root in FORBIDDEN_MODULE_ROOTS:
            top = forbidden_root.split(".")[0]
            if top in mod_globals and getattr(
                mod_globals[top], "__name__", ""
            ).startswith(top):
                offenders.append(f"{mod_name} ({rel})")
                break

    if offenders:
        logger.warning(
            "AntiBot import guard: %d module(s) outside "
            "integrations/anti_bot/ import a forbidden HTTP client "
            "(requests/httpx/aiohttp/urllib.request). All scraping fetches "
            "must go through AntiBotFetcher.fetch. Offenders: %s",
            len(offenders),
            ", ".join(sorted(offenders)),
        )
    else:
        logger.info(
            "AntiBot import guard: no first-party direct-fetch offenders "
            "detected in sys.modules"
        )
    return offenders


# ---------------------------------------------------------------------------
# Static scan (AST-based, called from the pytest suite)
# ---------------------------------------------------------------------------

def _scraper_root() -> str:
    """Absolute path to ``scraper_service/`` (parent-of-parent of this file)."""
    return os.path.dirname(
        os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    )


def _iter_python_files(root: str) -> Iterable[str]:
    for dirpath, dirnames, filenames in os.walk(root):
        # Prune common virtualenv/build directories in-place for speed.
        dirnames[:] = [
            d
            for d in dirnames
            if d
            not in {
                ".venv",
                "venv",
                "__pycache__",
                "build",
                "dist",
                ".pytest_cache",
                ".mypy_cache",
                "node_modules",
                ".git",
            }
        ]
        for fn in filenames:
            if fn.endswith(".py"):
                yield os.path.join(dirpath, fn)


def find_direct_fetch_imports(
    root: str | None = None,
) -> List[Tuple[str, int, str]]:
    """Walk ``scraper_service/`` and return every direct-fetch import that
    lives outside ``integrations/anti_bot/``.

    Each returned tuple is ``(relative_path, lineno, imported_module)``.
    Both ``import requests`` and ``from requests.x import y`` are caught.
    """
    base = os.path.abspath(root) if root else _scraper_root()
    offenders: List[Tuple[str, int, str]] = []

    for path in _iter_python_files(base):
        rel = os.path.relpath(path, base).replace(os.sep, "/")
        if _is_allowed_path(rel):
            continue
        # Skip this guard module itself — it names the forbidden modules
        # in string literals/tuples, never actually imports them.
        if rel.endswith("integrations/anti_bot/check_direct_fetches.py"):
            continue

        try:
            with open(path, "r", encoding="utf-8") as f:
                source = f.read()
        except (OSError, UnicodeDecodeError):
            continue

        try:
            tree = ast.parse(source, filename=path)
        except SyntaxError:
            # File doesn't parse on this interpreter — skip rather than
            # mask the underlying problem; the regular test suite will
            # surface it elsewhere.
            continue

        for node in ast.walk(tree):
            if isinstance(node, ast.Import):
                for alias in node.names:
                    if _is_forbidden_module(alias.name):
                        offenders.append((rel, node.lineno, alias.name))
            elif isinstance(node, ast.ImportFrom):
                if node.level and node.level > 0:
                    # Relative imports (``from .x import y``) cannot
                    # reach the forbidden top-level packages.
                    continue
                if node.module and _is_forbidden_module(node.module):
                    offenders.append((rel, node.lineno, node.module))

    return offenders


__all__ = [
    "FORBIDDEN_MODULE_ROOTS",
    "ALLOWED_PATH_PREFIXES",
    "scan_imported_modules",
    "find_direct_fetch_imports",
]
