"""Centralized enum definitions for the scraper service."""
from enum import Enum


class ChallengeType(str, Enum):
    """Types of anti-bot challenges encountered during scraping."""
    CLOUDFLARE = "cloudflare"
    RECAPTCHA = "recaptcha"
    HCAPTCHA = "hcaptcha"
    JS_CHALLENGE = "js_challenge"


class CrawlingStrategyType(str, Enum):
    """Crawling strategy approaches."""
    DEFAULT = "default"
    AGGRESSIVE = "aggressive"
    CONSERVATIVE = "conservative"
    STEALTH = "stealth"


class OptimizationMode(str, Enum):
    """Performance optimization modes."""
    ENABLED = "enabled"
    DISABLED = "disabled"
    AUTO = "auto"


class ServiceStatus(str, Enum):
    """External service availability status (Python-internal, superset of all usages)."""
    HEALTHY = "healthy"
    DEGRADED = "degraded"
    UNHEALTHY = "unhealthy"
    UNKNOWN = "unknown"
    CHECKING = "checking"
    RECOVERING = "recovering"
    DISABLED = "disabled"
    AVAILABLE = "available"
    UNAVAILABLE = "unavailable"
