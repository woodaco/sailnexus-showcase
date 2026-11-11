"""
Session warm-up — establish cf_clearance + session cookies for every
domain a scrape run will touch, BEFORE real requests go out.

Cloudflare's IUAM challenge rate is highest on first-hit (cold) requests
from a given IP + UA combo. Warming each unique domain in the URL list
with a cheap GET / establishes the cf_clearance cookie in the session
pool, so the subsequent real fetches reuse the warm session.

Behavior:
 - Iterate unique domains extracted from the URL list.
 - For each domain, issue GET https://{domain}/ via AntiBotFetcher.fetch
 with the configured anti-bot strategy.
 - Cap each warmup at config.warmup_timeout_ms (default 10s).
 - Failures are logged at INFO and ignored — warmup is best-effort.
 - Returns a summary dict for observability.

Gated by AntiBotConfig.enable_session_warmup.
"""
from __future__ import annotations

import asyncio
import logging
import time
from typing import Dict, Iterable, List, Set
from urllib.parse import urlparse

logger = logging.getLogger(__name__)


async def warmup_domains(
    fetcher,
    urls: Iterable[str],
    config,
) -> Dict[str, dict]:
    """Warm up the session pool for every unique domain in `urls`.

    Args:
    fetcher: an AntiBotFetcher instance
    urls: iterable of URLs about to be scraped
    config: AntiBotConfig

    Returns:
    Dict keyed by domain with per-domain outcome info.
    """
    if not config.enable_session_warmup:
        logger.debug("Warmup disabled via config.enable_session_warmup")
        return {}

    domains = _unique_domains(urls)
    if not domains:
        return {}

    logger.info(f"Warming up {len(domains)} domains (timeout={config.warmup_timeout_ms}ms each)")

    results: Dict[str, dict] = {}
    # Run warmups in parallel — they're bounded by the rate limiter per
    # domain and there's no cross-domain interference.
    tasks = [
        asyncio.create_task(_warmup_one(fetcher, domain, config))
        for domain in domains
    ]
    for domain, task in zip(domains, tasks):
        try:
            results[domain] = await task
        except Exception as e:
            logger.info(f"Warmup[{domain}] task raised (non-fatal): {e}")
            results[domain] = {"success": False, "error": str(e)}

    successful = sum(1 for r in results.values() if r.get("success"))
    logger.info(f"Warmup complete: {successful}/{len(domains)} domains ready")
    return results


async def _warmup_one(fetcher, domain: str, config) -> dict:
    url = f"https://{domain}/"
    budget = config.warmup_timeout_ms / 1000.0
    started = time.monotonic()

    try:
        result = await asyncio.wait_for(
            fetcher.fetch(url, strategy=config.default_fetch_strategy),
            timeout=budget,
        )
    except asyncio.TimeoutError:
        elapsed = (time.monotonic() - started) * 1000.0
        logger.info(f"Warmup[{domain}] timed out after {elapsed:.0f}ms")
        return {"success": False, "error": "timeout", "elapsed_ms": elapsed}
    except Exception as e:
        elapsed = (time.monotonic() - started) * 1000.0
        logger.info(f"Warmup[{domain}] failed: {e}")
        return {"success": False, "error": str(e), "elapsed_ms": elapsed}

    elapsed = (time.monotonic() - started) * 1000.0
    return {
        "success": result.success,
        "classification": result.classification.value,
        "strategy_used": result.strategy_used,
        "elapsed_ms": elapsed,
    }


def _unique_domains(urls: Iterable[str]) -> List[str]:
    seen: Set[str] = set()
    ordered: List[str] = []
    for url in urls:
        try:
            domain = urlparse(url).netloc.lower().strip()
        except Exception:
            continue
        if not domain or domain in seen:
            continue
        seen.add(domain)
        ordered.append(domain)
    return ordered
