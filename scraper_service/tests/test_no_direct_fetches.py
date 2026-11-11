"""Regression test enforcing the AntiBotFetcher single-fetch-path rule.

Per ``CLAUDE.md``, scraping fetches in ``scraper_service`` must go through
``integrations.anti_bot.fetcher.AntiBotFetcher.fetch``. Any scraping-side
module that imports ``requests`` / ``httpx`` / ``aiohttp`` /
``urllib.request`` at the top level is a rule violation.

Non-scraping HTTP integrations (LLM transport, .NET backend callbacks,
service-health probes, vector DB, vision/image APIs, dev tooling) are
explicitly allowlisted in
``integrations.anti_bot.check_direct_fetches.ALLOWED_PATH_PREFIXES`` —
they don't fetch target scraping URLs and are therefore out of
AntiBotFetcher's scope by design.

If this test fails, either:

1. Route the new fetch through ``AntiBotFetcher.fetch`` (preferred), or
2. If the new code is a non-scraping HTTP integration, add its path to
   ``ALLOWED_PATH_PREFIXES`` with a one-line justification comment.
"""

from __future__ import annotations

import pytest

from integrations.anti_bot.check_direct_fetches import (
    find_direct_fetch_imports,
)


def test_no_direct_fetch_imports_outside_anti_bot() -> None:
    offenders = find_direct_fetch_imports()
    if offenders:
        formatted = "\n".join(
            f"  {path}:{lineno}  imports {module}"
            for path, lineno, module in offenders
        )
        pytest.fail(
            "Direct HTTP-client imports found outside "
            "integrations/anti_bot/. All scraping fetches must go "
            "through AntiBotFetcher.fetch. Offenders:\n" + formatted
        )
