"""Database / test-mode / snapshot loading for :class:`Config`.

Hosts the async ``load_from_database*`` paths, the test-mode bootstrap, the
on-disk fallback snapshot, and the global cache-invalidation hook.
"""

import asyncio
import json
import logging
import os
from datetime import datetime, timezone

logger = logging.getLogger(__name__)


class LoadingMixin:
    # Test mode

    def _check_test_mode(self) -> bool:
        test_mode_env = os.getenv('PYTHON_TEST_MODE', 'false').lower()
        is_test = test_mode_env in ('true', '1', 'yes', 'on')

        if is_test:
            try:
                logger.info("=" * 60)
                logger.info("TEST MODE ENABLED")
                logger.info("=" * 60)
                logger.info("Service will start with mock configuration.")
                logger.info("External service connections are DISABLED.")
                logger.info("This mode is for testing purposes only.")
                logger.info("=" * 60)
            except Exception:
                logging.info("[CONFIG] TEST MODE ENABLED - using mock configuration")

        return is_test

    def is_test_mode(self) -> bool:
        return self._test_mode

    def is_using_fallback_config(self) -> bool:
        """Returns True when the service started with default config because the backend was unreachable."""
        return self._using_fallback_config

    def _load_test_mode_config(self) -> None:
        from config.settings import TEST_MODE_CONFIG

        logger.info("Loading TEST MODE configuration...")
        # Populate the legacy flat dict from TEST_MODE_CONFIG so callers that
        # use `config.get('KEY')` still work.
        for key, value in TEST_MODE_CONFIG.items():
            self._db_config[key] = value

        # Also initialize the new single ConfigLoader with its own test-mode
        # fixtures so callers migrated to `get_config().llm.model_name` style
        # access can find a valid snapshot. Both paths are kept in sync because
        # they ultimately come from the same `.NET LlmDefaults` values.
        # Test-mode fixture construction is purely synchronous (no HTTP calls)
        # so we can bypass ConfigLoader.startup_load() and set the snapshot
        # directly — this works regardless of whether we're inside an event loop.
        try:
            from config.loader import get_config_loader
            from config.test_fixtures import build_test_mode_payload
            from config.health_status import HealthStatusValues

            loader = get_config_loader()
            if not loader.is_loaded:
                snapshot = build_test_mode_payload()
                loader._snapshot = snapshot  # direct assignment, no lock needed in sync test init
                HealthStatusValues.load_from_bootstrap(snapshot.enums.enums)
        except Exception as e:
            logger.warning(
                "Test-mode ConfigLoader init failed (non-fatal, new-style "
                "callers will still raise ConfigNotLoadedError): %s",
                e,
            )

        self._db_config_loaded = True
        logger.debug("TEST MODE configuration loaded: %d values", len(self._db_config))
        if hasattr(self, 'service_availability'):
            pass  # Services already marked unavailable

    # Database config loading (delegates to database_config module)

    async def load_from_database(self, force_reload: bool = False) -> None:
        """Load ALL configuration from the database via .NET API.

        In TEST MODE: Uses mock configuration instead of connecting to the backend.
        """
        if self._db_config_loaded and not force_reload:
            return

        if self._test_mode:
            self._load_test_mode_config()
            return

        if force_reload:
            logger.info("Force reloading configuration - invalidating all caches...")
            await self._invalidate_all_config_caches()

        try:
            from config.database_config import load_all_from_database
            await load_all_from_database(self._db_config, max_retries=60)

            self._db_config_loaded = True
            self._config_cache.clear()
            logger.info("Database configuration loaded successfully: %d values", len(self._db_config))

            # Save snapshot to disk for fallback
            await self._save_config_snapshot()

            if hasattr(self, 'service_availability'):
                self.service_availability.refresh(force_recheck=True, db_config=self._db_config)
                self._detect_missing_services()

        except Exception as e:
            logger.critical("Failed to load configuration from database: %s", e)
            raise

    async def _save_config_snapshot(self):
        """Save current config to disk as fallback for when backend is unavailable."""
        try:
            import aiofiles
            snapshot = {
                'values': dict(self._db_config) if hasattr(self, '_db_config') else {},
                'saved_at': datetime.now(timezone.utc).isoformat()
            }

            snapshot_path = os.path.join(
                os.path.dirname(os.path.dirname(os.path.dirname(__file__))), 'data', 'config_snapshot.json'
            )
            os.makedirs(os.path.dirname(snapshot_path), exist_ok=True)

            temp_path = f"{snapshot_path}.tmp"
            async with aiofiles.open(temp_path, 'w') as f:
                await f.write(json.dumps(snapshot, indent=2))
            os.replace(temp_path, snapshot_path)

            logger.debug("Config snapshot saved to disk")
        except Exception as e:
            logger.warning(f"Failed to save config snapshot: {e}")

    async def _load_config_snapshot(self) -> bool:
        """Load config from disk snapshot as fallback."""
        try:
            import aiofiles
            snapshot_path = os.path.join(
                os.path.dirname(os.path.dirname(os.path.dirname(__file__))), 'data', 'config_snapshot.json'
            )

            if not os.path.exists(snapshot_path):
                return False

            async with aiofiles.open(snapshot_path, 'r') as f:
                content = await f.read()

            snapshot = json.loads(content)
            values = snapshot.get('values', {})
            saved_at = snapshot.get('saved_at', 'unknown')

            if not values:
                return False

            # Apply snapshot values
            for key, value in values.items():
                self._db_config[key] = value

            logger.info(f"Loaded config snapshot from disk (saved at {saved_at})")
            return True
        except Exception as e:
            logger.warning(f"Failed to load config snapshot: {e}")
            return False

    async def load_from_database_or_fallback(self, quick_retries: int = 5) -> bool:
        """Try to load config from the backend with a short retry window.

        If the backend is unreachable, fall back to TEST_MODE_CONFIG defaults
        so the service can start in degraded mode. A background task will
        keep retrying until the real configuration is loaded.

        Returns True if real config was loaded, False if using fallback.
        """
        if self._db_config_loaded:
            return True

        if self._test_mode:
            self._load_test_mode_config()
            return True

        # Quick attempt with fewer retries (default 5 × 2s = 10 seconds)
        try:
            from config.database_config import load_all_from_database
            await load_all_from_database(self._db_config, max_retries=quick_retries)

            self._db_config_loaded = True
            self._using_fallback_config = False
            self._config_cache.clear()
            logger.info("Database configuration loaded successfully: %d values", len(self._db_config))

            # Save snapshot to disk for fallback
            await self._save_config_snapshot()

            if hasattr(self, 'service_availability'):
                self.service_availability.refresh(force_recheck=True, db_config=self._db_config)
                self._detect_missing_services()

            return True

        except Exception as e:
            # Backend is on the same compose network and MUST be reachable.
            # Historically this fell back to a stale disk snapshot → masked
            # real networking bugs (host.docker.internal routing, backend
            # crash loops) for hours. Hard-fail so compose's
            # `depends_on: backend: service_healthy` + restart policy
            # handles startup ordering correctly.
            logger.error(
                "Backend unreachable after %d attempts (%s). "
                "Refusing to start with stale config — exiting so compose "
                "can restart us once backend is healthy.",
                quick_retries, e,
            )
            raise RuntimeError(
                f"Bootstrap config fetch from backend failed: {e}"
            ) from e

    async def retry_load_from_database(self, interval: float = 30.0) -> None:
        """Background task that retries loading the real config from the backend.

        Runs until the config is successfully loaded, then stops.
        """
        from config.settings import TEST_MODE_CONFIG

        while self._using_fallback_config:
            await asyncio.sleep(interval)
            logger.info("Retrying database configuration load...")
            try:
                # Reset so load_from_database will actually try
                self._db_config_loaded = False
                self._using_fallback_config = False
                self._db_config.clear()
                self._config_cache.clear()

                from config.database_config import load_all_from_database
                await load_all_from_database(self._db_config, max_retries=3)

                self._db_config_loaded = True
                self._config_cache.clear()
                logger.info(
                    "Database configuration loaded successfully on background retry: %d values",
                    len(self._db_config),
                )

                if hasattr(self, 'service_availability'):
                    self.service_availability.refresh(force_recheck=True, db_config=self._db_config)
                    self._detect_missing_services()

                return  # Success — stop retrying

            except Exception as e:
                # Restore fallback state and try again later
                if not self._db_config_loaded:
                    for key, value in TEST_MODE_CONFIG.items():
                        if key not in self._db_config:
                            self._db_config[key] = value
                    self._db_config_loaded = True
                self._using_fallback_config = True
                logger.warning(
                    "Background config retry failed (%s). Will retry in %ds.",
                    e, int(interval),
                )

    async def _invalidate_all_config_caches(self):
        """Reset internal caches so the next load_from_database() re-fetches.

        The new ConfigLoader does NOT need per-provider cache invalidation —
        its `reload()` method does a full atomic re-fetch. This method just
        clears the legacy flat-dict cache so the next call to
        `load_from_database(force_reload=True)` rebuilds the projection.
        """
        self._config_cache.clear()
        self._db_config_loaded = False
        # Also invalidate the new single loader so the next load fetches fresh.
        from config.loader import get_config_loader
        loader = get_config_loader()
        if loader.is_loaded:
            loader._snapshot = None
