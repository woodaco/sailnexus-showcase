"""ConfigLoader — the single authority for DB-backed configuration.

This module replaces all 11 ``integrations/*_config_provider.py`` files with
one loader and one strict Pydantic snapshot. The rules:

1. **One batch fetch.** ``ConfigLoader.startup_load()`` makes exactly one HTTP
 call to ``/api/config/bootstrap/python`` which returns every config section
 in a single payload. No more 11 sequential round-trips.

2. **Fail loud.** Pydantic validates the payload against
 :class:`BootstrapPayload`. Any missing required field or wrong type raises
 ``ConfigLoaderError`` and the process dies at startup. There are no silent
 ``.get('key', 0)`` fallbacks anywhere in this path.

3. **Atomic swap.** ``reload()`` fetches a new payload, validates it, then
 replaces the stored snapshot via a single attribute assignment. Python's
 GIL guarantees this is atomic — in-flight callers see either the old
 snapshot or the new one, never a half-written hybrid.

4. **One test-mode path.** When ``PYTHON_TEST_MODE=true``, the loader bypasses
 the HTTP call and constructs the snapshot via
 :func:`config.test_fixtures.build_test_mode_payload`. That's the only
 place test-mode config values are defined.

Access pattern:

.. code-block:: python

 from config import get_config

 cfg = get_config() # BootstrapPayload
 model_name = cfg.llm.model_name
 rate_limit = cfg.anti_bot.rate_limit_max_delay_ms
 timeout = cfg.resilience.timeout_seconds

There is no per-section accessor and no mutation API. Fields come from the
backend, get validated once, and stay frozen until the next ``reload()``.
"""

from __future__ import annotations

import asyncio
import json
import logging
import os
from pathlib import Path
from typing import Optional

import httpx
# transport.http_pool is imported lazily inside the fetch function below —
# importing it here would trigger transport/__init__.py, whose submodules
# re-enter `from config import get_config` before this file has finished
# defining that symbol.
from pydantic import ValidationError

from constants.config_keys import ConfigKeys
from constants.http_headers import HttpHeaders

from config.schema import BootstrapPayload

logger = logging.getLogger(__name__)


# The batch endpoint on the .NET side. Single source for every config value.
BOOTSTRAP_ENDPOINT = "/api/config/bootstrap/python"

# HTTP timeout for the batch fetch. Backend cold-start can block its thread
# pool for 25-30s on first request (Hangfire registration, Stripe init,
# managed-LLM spawn, EF first-compile). 15s here used to produce false
# network-error timeouts that burned through our retry budget before backend
# warmed up. 30s rides through cold-start while still flagging a genuinely
# unreachable backend at a reasonable cadence. Timeouts trigger a loud
# `ConfigLoaderError` at startup, not a silent fallback.
BOOTSTRAP_HTTP_TIMEOUT_SECONDS = 30.0

# Default retry count for the initial fetch at startup. The .NET backend may
# be spinning up in parallel, so give it some grace time before giving up.
DEFAULT_STARTUP_RETRIES = 5
DEFAULT_STARTUP_RETRY_DELAY_SECONDS = 3.0

# Disk snapshot location for the degraded-mode fallback path. When
# ``startup_load()`` succeeds, the typed BootstrapPayload is serialized to
# this path so that on the next cold boot with the backend unreachable,
# new-style ``get_config()`` callers see a valid (stale) snapshot instead of
# raising ``ConfigNotLoadedError``. See :meth:`ConfigLoader.load_from_disk_snapshot`.
SNAPSHOT_DIR = Path(__file__).resolve().parent.parent / "data"
SNAPSHOT_FILENAME = "config_loader_snapshot.json"


class ConfigLoaderError(Exception):
    """Raised when the single config loader cannot fetch or validate config.

    This is a hard startup failure. The service must not run with an unvalidated
    or partial configuration snapshot — every DB-backed value must flow through
    the BootstrapPayload schema. If the backend is unreachable or the payload
    is malformed, raise this and let the process die.
    """


class ConfigNotLoadedError(Exception):
    """Raised when ``get_config()`` is called before ``startup_load()`` completes.

    Indicates a programming error: a module tried to read config during import
    or before the lifespan startup hook had a chance to run. Fix the caller,
    don't add a fallback here.
    """


class ConfigLoader:
    """Single-instance loader for the full BootstrapPayload.

    Access via :func:`get_config_loader`. The module-level singleton is
    created lazily on first call, but initialized explicitly by the service
    startup path via :meth:`startup_load`.
    """

    _instance: Optional["ConfigLoader"] = None

    def __init__(self) -> None:
        self._snapshot: Optional[BootstrapPayload] = None
        self._lock = asyncio.Lock()
        self._test_mode = self._detect_test_mode()

    # Singleton access

    @classmethod
    def get_instance(cls) -> "ConfigLoader":
        """Return the process-wide loader singleton.

        Creates it lazily on first call. Do NOT rely on this to trigger
        loading — call :meth:`startup_load` explicitly from the lifespan hook.
        """
        if cls._instance is None:
            cls._instance = cls()
        return cls._instance

    @classmethod
    def reset_for_tests(cls) -> None:
        """Drop the singleton so tests can construct a fresh loader.

        Only call this from test fixtures. Production code must not rely on
        the loader being resettable.
        """
        cls._instance = None

    # Test mode detection

    @staticmethod
    def _detect_test_mode() -> bool:
        value = os.getenv(ConfigKeys.PYTHON_TEST_MODE, "false").lower()
        return value in ("true", "1", "yes", "on")

    @property
    def test_mode(self) -> bool:
        return self._test_mode

    # Snapshot access

    @property
    def is_loaded(self) -> bool:
        return self._snapshot is not None

    def get(self) -> BootstrapPayload:
        """Return the current snapshot. Raises if not loaded."""
        if self._snapshot is None:
            raise ConfigNotLoadedError(
                "ConfigLoader.get() called before startup_load() completed. "
                "The lifespan hook must call get_config_loader().startup_load() "
                "before any module that reads config is imported or invoked."
            )
        return self._snapshot

    # Loading

    async def startup_load(
        self,
        max_retries: int = DEFAULT_STARTUP_RETRIES,
        retry_delay_seconds: float = DEFAULT_STARTUP_RETRY_DELAY_SECONDS,
    ) -> BootstrapPayload:
        """Load the config snapshot at service startup.

        In test mode: builds the snapshot from the fixture factory.
        In normal mode: fetches from the .NET batch endpoint and validates.

        Retries transient network errors up to ``max_retries`` times before
        giving up with :class:`ConfigLoaderError`.
        """
        async with self._lock:
            if self._test_mode:
                # Import lazily to avoid a circular import between
                # config.loader and config.test_fixtures (which depends on
                # the schemas this module re-exports).
                from config.test_fixtures import build_test_mode_payload

                self._snapshot = build_test_mode_payload()
                self._rebind_health_status(self._snapshot)
                logger.info(
                    "ConfigLoader: test mode — snapshot built from fixtures "
                    "(schema_version=%s)",
                    self._snapshot.schema_version,
                )
                return self._snapshot

            payload = await self._fetch_bootstrap(max_retries, retry_delay_seconds)
            self._snapshot = payload
            self._rebind_health_status(payload)
            self._save_snapshot_to_disk(payload)
            self._assert_extraction_field_parity(payload)
            logger.info(
                "ConfigLoader: config loaded from %s "
                "(schema_version=%s, generated_at=%s)",
                BOOTSTRAP_ENDPOINT,
                payload.schema_version,
                payload.generated_at,
            )
            return payload

    async def reload(self) -> BootstrapPayload:
        """Refresh the snapshot by re-fetching from the backend.

        Called by the hot-reload webhook after an admin updates config in the
        .NET UI. The swap is atomic — in-flight requests that already read
        the old snapshot complete with their original values; subsequent
        reads see the new values.
        """
        async with self._lock:
            if self._test_mode:
                logger.info("ConfigLoader: reload is a no-op in test mode")
                return self._snapshot  # type: ignore[return-value]

            payload = await self._fetch_bootstrap(max_retries=2, retry_delay=1.0)
            self._snapshot = payload
            self._rebind_health_status(payload)
            self._save_snapshot_to_disk(payload)
            logger.info(
                "ConfigLoader: hot-reload complete "
                "(schema_version=%s, generated_at=%s)",
                payload.schema_version,
                payload.generated_at,
            )
            return payload

    async def load_from_disk_snapshot(self, path: Optional[Path] = None) -> bool:
        """Populate ``self._snapshot`` from a previously-saved disk snapshot.

        Used by the degraded-mode fallback path in ``config.core`` when the
        backend is unreachable at boot. Returns ``True`` on success, ``False``
        if the file doesn't exist or validation fails.

        The snapshot file is written by :meth:`_save_snapshot_to_disk` after
        every successful ``startup_load`` / ``reload``, so the stale data is
        at most as old as the last successful backend fetch. Services that
        call ``get_config()`` during the first-boot race window see this
        stale data instead of ``ConfigNotLoadedError``, and the normal
        background retry eventually refreshes it.
        """
        snapshot_path = path or (SNAPSHOT_DIR / SNAPSHOT_FILENAME)
        if not snapshot_path.exists():
            logger.debug(
                "ConfigLoader disk snapshot not found at %s — first boot or cleared",
                snapshot_path,
            )
            return False

        try:
            raw = snapshot_path.read_text(encoding="utf-8")
            data = json.loads(raw)
            payload = BootstrapPayload.model_validate(data)
        except (OSError, json.JSONDecodeError) as e:
            logger.warning(
                "ConfigLoader disk snapshot at %s could not be read: %s — "
                "services will wait for background retry to succeed",
                snapshot_path,
                e,
            )
            return False
        except ValidationError as ve:
            logger.warning(
                "ConfigLoader disk snapshot at %s failed schema validation: %s — "
                "the schema may have changed since the snapshot was written; "
                "services will wait for background retry to succeed",
                snapshot_path,
                ve,
            )
            return False

        async with self._lock:
            self._snapshot = payload
            self._rebind_health_status(payload)

        logger.info(
            "ConfigLoader populated from disk snapshot for degraded mode "
            "(schema_version=%s, generated_at=%s)",
            payload.schema_version,
            payload.generated_at,
        )
        return True

    def _save_snapshot_to_disk(self, payload: BootstrapPayload) -> None:
        """Serialize the validated payload to disk for the next cold boot.

        Uses atomic temp-then-rename so a mid-write crash can't leave a
        corrupt snapshot file. Failures are logged but never raised —
        disk writes are best-effort; the live snapshot in memory is the
        source of truth during the current process lifetime.
        """
        snapshot_path = SNAPSHOT_DIR / SNAPSHOT_FILENAME
        try:
            SNAPSHOT_DIR.mkdir(parents=True, exist_ok=True)
            # Use camelCase aliases on the wire so the file mirrors exactly
            # what the backend returns — load_from_disk_snapshot round-trips
            # through the same BootstrapPayload.model_validate path as a live
            # HTTP response.
            serialized = payload.model_dump(mode="json", by_alias=True)
            temp_path = snapshot_path.with_suffix(snapshot_path.suffix + ".tmp")
            temp_path.write_text(
                json.dumps(serialized, indent=2, ensure_ascii=False),
                encoding="utf-8",
            )
            os.replace(temp_path, snapshot_path)
            logger.debug("ConfigLoader snapshot saved to %s", snapshot_path)
        except Exception as e:
            logger.warning("Failed to save ConfigLoader disk snapshot: %s", e)

    @staticmethod
    def _rebind_health_status(payload) -> None:
        """Repopulate the ``health_status`` singleton from a payload.

        Keeps the PascalCase string constants in sync with whatever the .NET
        backend currently reports for the HealthStatus enum. Called after
        every successful load or reload.
        """
        from config.health_status import HealthStatusValues

        HealthStatusValues.load_from_bootstrap(payload.enums.enums)

    @staticmethod
    def _assert_extraction_field_parity(payload) -> None:
        """Fail loud if the Python Pydantic schemas have drifted from the
        C# seeder field catalog.

        The production prompt catalog is seeded by
        ``Data/ExtractionTemplatesSeeder.cs``. Python Pydantic models
        validate what the LLM returns. Drift between the two is exactly
        the class of silent bug that motivated this guard. Called after
        every successful bootstrap fetch (not on disk-snapshot fallback
        — can't verify against stale data).

        Only the ``boat_listing`` extraction template is checked here;
        add more as other Pydantic response-models come online.
        """
        boat_listing = payload.extraction.get_template_by_key("boat_listing")
        if boat_listing is None:
            # No template seeded yet (fresh DB); drift check is a no-op
            # because there's nothing to diff against. Re-seeding will
            # produce the row and the next reload triggers the check.
            return
        seeded_names = {f.field_name for f in boat_listing.field_schemas}
        # Import lazily to avoid a circular import during module init.
        from schemas.boat_listing_schema import assert_field_parity

        assert_field_parity(seeded_names)

    # HTTP fetch + validate

    async def _fetch_bootstrap(
        self,
        max_retries: int,
        retry_delay: float,
    ) -> BootstrapPayload:
        """Fetch and validate the bootstrap payload from the .NET backend.

        Raises ConfigLoaderError on any failure. No silent fallback to
        defaults, no partial-payload acceptance.
        """
        backend_url = os.environ.get(ConfigKeys.ASPNET_BASE_URL)
        if not backend_url:
            raise ConfigLoaderError(
                f"{ConfigKeys.ASPNET_BASE_URL} environment variable is not set — "
                "cannot fetch config from backend."
            )
        api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY)
        if not api_key:
            raise ConfigLoaderError(
                f"{ConfigKeys.PYTHON_SCRAPER_API_KEY} environment variable is not set — "
                "cannot authenticate with backend."
            )

        url = f"{backend_url.rstrip('/')}{BOOTSTRAP_ENDPOINT}"
        headers = {HttpHeaders.API_KEY: api_key}

        last_error: Optional[Exception] = None
        for attempt in range(1, max_retries + 1):
            try:
                from transport.http_pool import HttpClientKind, get_client

                client = get_client(HttpClientKind.Internal)
                response = await client.get(url, headers=headers, timeout=BOOTSTRAP_HTTP_TIMEOUT_SECONDS)
                if response.status_code == 401:
                    raise ConfigLoaderError(
                        f"Bootstrap fetch rejected with 401 Unauthorized at {url}. "
                        "Check that PYTHON_SCRAPER_API_KEY matches the backend's "
                        "expected API key."
                    )

                if response.status_code == 404:
                    raise ConfigLoaderError(
                        f"Bootstrap endpoint {url} returned 404. "
                        "The .NET backend is running but does not expose the batch "
                        "bootstrap endpoint — the build is out of date. Rebuild "
                        "and redeploy the .NET backend."
                    )

                if response.status_code != 200:
                    last_error = ConfigLoaderError(
                        f"Bootstrap fetch failed with HTTP {response.status_code} "
                        f"at {url}: {response.text[:500]}"
                    )
                    if attempt < max_retries:
                        logger.warning(
                            "Bootstrap fetch attempt %d/%d returned HTTP %d — "
                            "retrying in %.1fs",
                            attempt,
                            max_retries,
                            response.status_code,
                            retry_delay,
                        )
                        await asyncio.sleep(retry_delay)
                        continue
                    raise last_error

                raw = response.json()
                try:
                    return BootstrapPayload.model_validate(raw)
                except ValidationError as ve:
                    # Build an operator-readable summary that points to the
                    # exact offending key path(s) for each validation error.
                    # `extra_forbidden` errors (unknown fields) and `missing`
                    # errors are the two most common drift signals.
                    offenders: list[str] = []
                    for err in ve.errors():
                        loc = ".".join(str(p) for p in err.get("loc", ()))
                        etype = err.get("type", "?")
                        msg = err.get("msg", "")
                        offenders.append(f"  - [{etype}] {loc or '<root>'}: {msg}")
                    offender_block = "\n".join(offenders) if offenders else str(ve)
                    raise ConfigLoaderError(
                        "Bootstrap payload failed schema validation. "
                        "Offending key(s):\n"
                        f"{offender_block}\n\n"
                        "Every required field on the .NET side must match the "
                        "Python Pydantic schema in config/schema.py, and unknown "
                        "fields are forbidden (extra='forbid' on every block). "
                        "If a new field was added to LlmConfiguration (or any "
                        "other config entity), update BootstrapPayload and the "
                        "PythonBootstrapController DTO in lockstep."
                    ) from ve

            except httpx.RequestError as e:
                last_error = ConfigLoaderError(
                    f"Bootstrap fetch failed with network error at {url}: {e}"
                )
                if attempt < max_retries:
                    logger.warning(
                        "Bootstrap fetch attempt %d/%d network error: %s — "
                        "retrying in %.1fs",
                        attempt,
                        max_retries,
                        e,
                        retry_delay,
                    )
                    await asyncio.sleep(retry_delay)
                    continue
                raise last_error from e

        # Defensive — the retry loop always either returns or raises above.
        raise last_error or ConfigLoaderError(
            f"Bootstrap fetch failed after {max_retries} attempts with no recorded error"
        )


# ═════════════════════════════════════════════════════════════════════════════
# Module-level accessors — the public API of this package.
# ═════════════════════════════════════════════════════════════════════════════


def get_config_loader() -> ConfigLoader:
    """Return the process-wide ConfigLoader singleton."""
    return ConfigLoader.get_instance()


def get_config() -> BootstrapPayload:
    """Return the validated config snapshot.

    Raises :class:`ConfigNotLoadedError` if called before startup_load
    completes. This is a programming error — fix the caller, don't add
    a fallback here.

    This is the ONLY accessor for DB-backed config values in the scraper
    service. There is no per-section ``get_llm_config()`` /
    ``get_anti_bot_config()`` shim — those are deleted as part of Phase 1.
    """
    return ConfigLoader.get_instance().get()
