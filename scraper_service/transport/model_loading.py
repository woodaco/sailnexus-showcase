"""Model loading and readiness helpers for local LLM servers.

Extracted from ``integrations.llm_client`` (lines 64–864) as part of
Phase 3e. These are pure-function helpers — no instance state, no
singletons. ``LocalLlmTransport`` calls them when a server returns a
model-loading error or when warmup is requested.
"""

from __future__ import annotations

import asyncio
import logging
import time

import httpx

from transport.http_pool import get_llm_http_pool
from integrations.llm_model_utils import find_matching_server_model

logger = logging.getLogger(__name__)

MODEL_LOADING_ERRORS = [
    "llm server loading model",
    "model is loading",
    "loading model",
    "model not loaded",
    "waiting for model",
    "initializing model",
]


def is_model_loading_error(error_text: str) -> bool:
    """Return True if *error_text* indicates a model is still loading."""
    lower = error_text.lower()
    return any(p in lower for p in MODEL_LOADING_ERRORS)


async def wait_for_model_ready(
    server_url: str,
    model: str,
    *,
    timeout: float = 180.0,
    retry_delay: float = 2.0,
) -> bool:
    """Poll a local LLM server until the model is ready.

    Sends a minimal ``/v1/completions`` request and checks the status
    code. HTTP 200 = ready. HTTP 500 with a loading-error pattern =
    still loading (retry). Other responses = give up.

    Returns True if the model became ready, False on timeout or error.
    """
    start = time.monotonic()
    attempt = 0

    logger.debug("Waiting for model %s on %s (timeout: %.0fs)", model, server_url, timeout)

    pool = get_llm_http_pool()
    probe_timeout = httpx.Timeout(connect=5.0, read=30.0, write=10.0, pool=5.0)

    while time.monotonic() - start < timeout:
        attempt += 1
        try:
            resp = await pool.post(
                f"{server_url.rstrip('/')}/v1/completions",
                json={"model": model, "prompt": "test", "stream": False, "max_tokens": 1},
                timeout=probe_timeout,
            )

            if resp.status_code == 200:
                elapsed = time.monotonic() - start
                logger.debug("Model %s ready after %.1fs", model, elapsed)
                return True

            if resp.status_code == 500 and is_model_loading_error(resp.text):
                logger.debug("Model %s still loading (attempt %d)", model, attempt)
                await asyncio.sleep(retry_delay)
                continue

            logger.warning("Unexpected status %d while waiting for model %s", resp.status_code, model)
            await asyncio.sleep(retry_delay)

        except httpx.TimeoutException:
            logger.debug("Model readiness probe timed out (attempt %d)", attempt)
            await asyncio.sleep(retry_delay)

        except httpx.ConnectError:
            logger.warning("Cannot connect to %s (attempt %d)", server_url, attempt)
            await asyncio.sleep(retry_delay)

        except Exception as exc:
            logger.error("Error checking model status on %s: %s", server_url, exc)
            await asyncio.sleep(retry_delay)

    elapsed = time.monotonic() - start
    logger.error(
        "Timeout waiting for model %s on %s after %.1fs (%d attempts)",
        model, server_url, elapsed, attempt,
    )
    return False


async def trigger_model_load(
    server_url: str,
    model: str,
    *,
    timeout: float = 10.0,
) -> bool:
    """Send a minimal request to trigger model loading on a server.

    Some servers (llama-server, Ollama) automatically swap models when a
    request arrives for a model that is not currently loaded. This
    function triggers that swap without waiting for the full load.

    If the config model name differs from the server's native name the
    function resolves it via ``/v1/models`` first.

    Returns True if the trigger succeeded (or was accepted), False on
    hard error.
    """
    server_url = server_url.rstrip("/")
    target_model = model
    pool = get_llm_http_pool()

    try:
        resolve_timeout = httpx.Timeout(connect=3.0, read=5.0, write=3.0, pool=3.0)
        resp = await pool.get(f"{server_url}/v1/models", timeout=resolve_timeout)
        if resp.status_code == 200:
            server_models = [m.get("id", "") for m in resp.json().get("data", [])]
            native_name = find_matching_server_model(target_model, server_models)
            if native_name and native_name != target_model:
                logger.info("Resolved config model '%s' to server name '%s' on %s", target_model, native_name, server_url)
                target_model = native_name
    except Exception as exc:
        logger.debug("Could not resolve model name on %s, using config name: %s", server_url, exc)

    logger.info("Triggering model load for %s on %s", target_model, server_url)

    try:
        trigger_timeout = httpx.Timeout(connect=5.0, read=timeout, write=5.0, pool=5.0)
        resp = await pool.post(
            f"{server_url}/v1/completions",
            json={"model": target_model, "prompt": "", "stream": False, "max_tokens": 0},
            timeout=trigger_timeout,
        )

        if resp.status_code == 200:
            logger.info("Model load triggered successfully for %s on %s", target_model, server_url)
            return True

        if resp.status_code == 500:
            lower = resp.text.lower()
            if "loading" in lower or "model" in lower:
                logger.info("Model %s is now loading on %s", target_model, server_url)
                return True
            logger.warning("Model load trigger failed on %s: %s", server_url, resp.text)
            return False

        logger.warning("Model load trigger returned %d on %s: %s", resp.status_code, server_url, resp.text)
        return False

    except httpx.TimeoutException:
        logger.warning(
            "Model load trigger timed out on %s — treating as success "
            "(server likely accepted and is loading weights)",
            server_url,
        )
        return True

    except httpx.ConnectError as exc:
        logger.warning("Cannot connect to %s for model load: %s", server_url, exc)
        return False

    except Exception as exc:
        logger.error("Error triggering model load on %s: %s", server_url, exc)
        return False


__all__ = [
    "MODEL_LOADING_ERRORS",
    "is_model_loading_error",
    "wait_for_model_ready",
    "trigger_model_load",
]
