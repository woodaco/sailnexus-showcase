"""
Browser layer — stealth injection and UA registry.

The legacy BrowserManager + AntiDetectionService + stealth_injection
modules were removed in Phase 3 of the anti-bot rebuild. Their
responsibilities now live in:

 - browser.user_agents — single UA/fingerprint source of truth
 - browser.stealth — pre-navigation Playwright init script
 - integrations.anti_bot.* — FlareSolverr, session pool, fetcher,
 circuit breaker, rate limiter, learner

See the module docstrings in browser/user_agents.py and browser/stealth.py
for the new architecture.
"""

from .user_agents import UaBundle, UAFamily, pick_family_for_user_agent, ua_bundle
from .stealth import get_stealth_js, install_stealth
from .resource_optimizer import ResourceOptimizer, ResourceType, OptimizationLevel, ResourceMetrics

__all__ = [
    # Stealth + UA (Phase 3)
    "UaBundle",
    "UAFamily",
    "ua_bundle",
    "pick_family_for_user_agent",
    "get_stealth_js",
    "install_stealth",
    # Resource optimization (unrelated to fetch path; survives Phase 3 cleanup)
    "ResourceOptimizer",
    "ResourceType",
    "OptimizationLevel",
    "ResourceMetrics",
]
