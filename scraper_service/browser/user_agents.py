"""
User Agent Registry — SailNexus shim over the shared ``ghost`` package.

The fingerprint presets, ``UaBundle`` shape, ``UAFamily`` enum, and
``pick_family_for_user_agent`` now live in **portal.fingerprint** (the single
source of truth shared with house-hunt-routine and Hermes — see
``~/repos/ghost-browser``). This module keeps SailNexus's one piece of
deployment-specific behavior: sourcing the *current* UA strings from the
DB-driven ``AntiBotConfig`` and pairing them with ghost's canonical fingerprint
via :func:`ghost.fingerprint.build_bundle`.

No scraper code should hard-code a UA string. Use
``from browser.user_agents import ua_bundle`` and pass a family.
"""
from __future__ import annotations

# Re-export the canonical primitives from portal (single source of truth;
# the package was renamed ghost -> portal, and the ghost shim dies at v3.0.0).
from portal.fingerprint import (  # noqa: F401
    UaBundle,
    UAFamily,
    _FINGERPRINT_PRESETS,
    build_bundle,
    pick_family_for_user_agent,
)


def ua_bundle(family: "UAFamily | str" = UAFamily.CHROME_WINDOWS) -> UaBundle:
    """Return the UA + fingerprint bundle for the requested family.

    UA strings are pulled from AntiBotConfig (DB-driven) — one row update
    refreshes the whole deployment. If the config isn't loaded yet this raises
    rather than returning stale strings, because fingerprint drift is the whole
    thing we're trying to fix. The fingerprint preset comes from ghost.
    """
    from config import get_config

    if isinstance(family, str):
        family = UAFamily(family)

    config = get_config().anti_bot

    if family == UAFamily.CHROME_WINDOWS:
        user_agent = config.current_chrome_ua_windows
    elif family == UAFamily.CHROME_MAC:
        user_agent = config.current_chrome_ua_mac
    elif family == UAFamily.FIREFOX_WINDOWS:
        user_agent = config.current_firefox_ua_windows
    else:
        raise ValueError(f"Unknown UA family: {family}")

    if not user_agent:
        raise ValueError(
            f"AntiBotConfig is missing the UA string for {family.value}. "
            f"Seed or update AntiBotConfigurations.Current{family.name}."
        )

    return build_bundle(family, user_agent)
