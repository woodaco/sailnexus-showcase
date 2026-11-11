"""
Stealth injection — SailNexus shim over the shared ``ghost`` package.

The stealth JS blob is now defined once in **portal.hardening.get_hardening_js**
(byte-identical to the previous SailNexus implementation; it was ported from
here). This module re-exports it and keeps SailNexus's Crawl4AI-specific
``install_stealth(crawler, ...)`` glue — the part that knows how to reach a
Crawl4AI crawler's underlying Playwright BrowserContext.

Contract (unchanged for all callers):
 - get_stealth_js(bundle) — return the JS blob (pure function).
 - install_stealth(crawler, bundle_or_user_agent) — register the pre-navigation
   init script on the crawler's context. Returns True on success, never raises
   on a failed install (degrades to "no stealth").
"""
from __future__ import annotations

import logging
from typing import Any

# Single source of truth for the stealth JS. portal.hardening is the renamed
# ghost.stealth (shim removed at ghost-browser v3.0.0); keep the local
# get_stealth_js name so the rest of scraper_service is untouched.
from portal.hardening import get_hardening_js as get_stealth_js  # noqa: F401

from browser.user_agents import UaBundle, pick_family_for_user_agent, ua_bundle

logger = logging.getLogger(__name__)


async def install_stealth(crawler, bundle_or_user_agent: Any = None) -> bool:
    """Install the stealth init script on a Crawl4AI crawler.

    Accepts None (default Chrome Windows bundle), a UaBundle, or a raw UA str
    (matched to a fingerprint family). Returns True if installed on the
    underlying Playwright BrowserContext, False otherwise. Never raises.
    """
    # Resolve bundle
    if bundle_or_user_agent is None:
        bundle = ua_bundle()
    elif isinstance(bundle_or_user_agent, UaBundle):
        bundle = bundle_or_user_agent
    elif isinstance(bundle_or_user_agent, str):
        family = pick_family_for_user_agent(bundle_or_user_agent)
        bundle = ua_bundle(family)
    else:
        raise TypeError(
            f"install_stealth expects UaBundle, str, or None, got {type(bundle_or_user_agent).__name__}"
        )

    stealth_js = get_stealth_js(bundle)

    # Path 1: Crawl4AI 0.4+ hook API
    try:
        strategy = getattr(crawler, "crawler_strategy", None)
        if strategy and hasattr(strategy, "set_hook"):
            async def _hook(context, *args, **kwargs):
                try:
                    await context.add_init_script(stealth_js)
                except Exception as inner:
                    logger.warning(f"stealth init script add failed inside hook: {inner}")

            strategy.set_hook("on_page_context_created", _hook)
            logger.info("stealth installed via crawler_strategy.set_hook")
            return True
    except Exception as e:
        logger.debug(f"stealth set_hook path failed: {e}")

    # Path 2: direct context access (after crawler.__aenter__)
    try:
        strategy = getattr(crawler, "crawler_strategy", None)
        if strategy:
            context = getattr(strategy, "context", None)
            if context and hasattr(context, "add_init_script"):
                await context.add_init_script(stealth_js)
                logger.info("stealth installed via crawler_strategy.context.add_init_script")
                return True
    except Exception as e:
        logger.debug(f"stealth direct context path failed: {e}")

    # Path 3: top-level hooks dict
    try:
        hooks = getattr(crawler, "hooks", None)
        if isinstance(hooks, dict):
            async def _fallback_hook(context, *args, **kwargs):
                try:
                    await context.add_init_script(stealth_js)
                except Exception as inner:
                    logger.warning(f"stealth init script add failed in fallback hook: {inner}")

            hooks["on_page_context_created"] = _fallback_hook
            logger.info("stealth installed via crawler.hooks dict")
            return True
    except Exception as e:
        logger.debug(f"stealth hooks dict path failed: {e}")

    logger.warning(
        "Could not install stealth on Crawl4AI crawler — no supported hook API found. "
        "Scrape will proceed without pre-navigation stealth."
    )
    return False
