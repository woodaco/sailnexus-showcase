"""
Learned Rules Service

Fetches and applies learned extraction rules from the ASP.NET backend.
These rules are generated from moderator rejection feedback and help improve
extraction accuracy over time.

The service:
1. Fetches rules from ASP.NET for a given domain
2. Caches rules to avoid repeated API calls
3. Provides methods to check if selectors should be avoided
4. Flags fields that require additional validation
5. Provides parsing guidance for problematic fields
"""

from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from typing import Dict, List, Optional, Any, Set
from urllib.parse import quote
import json

from config.service_timeouts import get_service_timeouts

import structlog

logger = structlog.get_logger(__name__)
@dataclass
class AvoidSelectorRule:
    """Rule indicating a selector should be avoided for a field"""
    field_name: str
    selector: str
    reason: str
    confidence: float


@dataclass
class ValidationRule:
    """Rule indicating a field requires extra validation"""
    field_name: str
    config: Dict[str, Any]
    reason: str


@dataclass
class ParsingRule:
    """Rule providing parsing guidance for a field"""
    field_name: str
    rule_type: str  # PARSING_ADJUSTMENT or CURRENCY_CHECK
    config: Dict[str, Any]
    reason: str


@dataclass
class FallbackRule:
    """Rule indicating a field needs fallback extraction strategy"""
    field_name: str
    config: Dict[str, Any]
    reason: str


@dataclass
class DomainRules:
    """All learned rules for a domain"""
    domain: str
    rules_count: int
    avoid_selectors: List[AvoidSelectorRule] = field(default_factory=list)
    validation_rules: List[ValidationRule] = field(default_factory=list)
    parsing_rules: List[ParsingRule] = field(default_factory=list)
    fallback_rules: List[FallbackRule] = field(default_factory=list)
    last_updated: Optional[datetime] = None
    fetched_at: datetime = field(default_factory=datetime.utcnow)

    def is_stale(self, max_age_minutes: int = 30) -> bool:
        """Check if the cached rules are stale"""
        if self.fetched_at is None:
            return True
        return datetime.now(timezone.utc) - self.fetched_at > timedelta(minutes=max_age_minutes)


class LearnedRulesService:
    """
    Service for fetching and applying learned extraction rules.

    Usage:
    service = LearnedRulesService()

    # Get rules for a domain (fetches from ASP.NET if not cached)
    rules = await service.get_rules_for_domain("yachtworld.com")

    # Check if a selector should be avoided
    if service.should_avoid_selector("yachtworld.com", "Price", "//div[@class='price']"):
    # Use alternative selector
    pass

    # Check if a field needs extra validation
    if service.requires_validation("yachtworld.com", "Price"):
    # Add extra validation logic
    pass
    """

    def __init__(self):
        self._cache: Dict[str, DomainRules] = {}
        self._cache_max_age_minutes = 30

    async def get_rules_for_domain(self, domain: str, force_refresh: bool = False) -> DomainRules:
        """
        Get learned rules for a domain.

        Args:
        domain: The domain to get rules for (e.g., "yachtworld.com")
        force_refresh: If True, bypass cache and fetch fresh rules

        Returns:
        DomainRules containing all learned rules for the domain
        """
        # Normalize domain
        domain = domain.lower().strip()
        if domain.startswith("www."):
            domain = domain[4:]

        # Check cache
        if not force_refresh and domain in self._cache:
            cached = self._cache[domain]
            if not cached.is_stale(self._cache_max_age_minutes):
                logger.debug(f"Using cached rules for {domain}", rules_count=cached.rules_count)
                return cached

        # Fetch from ASP.NET
        try:
            rules = await self._fetch_rules_from_aspnet(domain)
            self._cache[domain] = rules
            logger.info(
                f"Fetched learned rules for {domain}",
                rules_count=rules.rules_count,
                avoid_selectors=len(rules.avoid_selectors),
                validation_rules=len(rules.validation_rules)
            )
            return rules
        except Exception as e:
            logger.error(f"Failed to fetch learned rules for {domain}: {e}")
            # Return empty rules on failure
            return DomainRules(domain=domain, rules_count=0)

    async def _fetch_rules_from_aspnet(self, domain: str) -> DomainRules:
        """Fetch learned rules from ASP.NET backend using AspNetHttpClient.

        Uses the established pattern for communication with .NET backend with proper:
        - X-API-Key header (configured as default header in httpx client)
        - SSL verification settings
        - Connection pooling and retry logic
        - Circuit breaker protection
        """
        from integrations.aspnet_http_client import get_aspnet_http_client

        # Residual HTTP client (default X-API-Key header + circuit breaker)
        aspnet_client = get_aspnet_http_client()
        client = await aspnet_client._get_client()

        # URL encode the domain
        encoded_domain = quote(domain, safe='')
        url = f"{aspnet_client.aspnet_base_url}/api/extraction-reviews/learned-rules/{encoded_domain}"

        response = await client.get(
            url,
            timeout=get_service_timeouts().medium_read_seconds,
        )

        if response.status_code == 200:
            data = response.json()
            return self._parse_rules_response(data)
        elif response.status_code == 401:
            logger.warning("Unauthorized fetching learned rules - check API key")
            return DomainRules(domain=domain, rules_count=0)
        else:
            logger.warning(f"Failed to fetch learned rules: {response.status_code} - {response.text[:200]}")
            return DomainRules(domain=domain, rules_count=0)

    def _parse_rules_response(self, data: Dict[str, Any]) -> DomainRules:
        """Parse the API response into DomainRules"""
        avoid_selectors = [
            AvoidSelectorRule(
                field_name=r.get("fieldName", ""),
                selector=r.get("selector", ""),
                reason=r.get("reason", ""),
                confidence=r.get("confidence", 0.0)
            )
            for r in data.get("avoidSelectors", [])
        ]

        validation_rules = [
            ValidationRule(
                field_name=r.get("fieldName", ""),
                config=json.loads(r.get("configJson", "{}") or "{}"),
                reason=r.get("reason", "")
            )
            for r in data.get("validationRules", [])
        ]

        parsing_rules = [
            ParsingRule(
                field_name=r.get("fieldName", ""),
                rule_type=r.get("ruleType", ""),
                config=json.loads(r.get("configJson", "{}") or "{}"),
                reason=r.get("reason", "")
            )
            for r in data.get("parsingRules", [])
        ]

        fallback_rules = [
            FallbackRule(
                field_name=r.get("fieldName", ""),
                config=json.loads(r.get("configJson", "{}") or "{}"),
                reason=r.get("reason", "")
            )
            for r in data.get("fallbackRules", [])
        ]

        last_updated = None
        if data.get("lastUpdated"):
            try:
                last_updated = datetime.fromisoformat(data["lastUpdated"].replace("Z", "+00:00"))
            except (ValueError, TypeError):
                pass

        return DomainRules(
            domain=data.get("domain", ""),
            rules_count=data.get("rulesCount", 0),
            avoid_selectors=avoid_selectors,
            validation_rules=validation_rules,
            parsing_rules=parsing_rules,
            fallback_rules=fallback_rules,
            last_updated=last_updated,
            fetched_at=datetime.now(timezone.utc)
        )

    def should_avoid_selector(self, domain: str, field_name: str, selector: str) -> bool:
        """
        Check if a selector should be avoided for a field.

        Args:
        domain: The domain being scraped
        field_name: The field being extracted
        selector: The CSS selector or XPath being used

        Returns:
        True if the selector should be avoided
        """
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return False

        for rule in rules.avoid_selectors:
            if rule.field_name.lower() == field_name.lower():
                # Check for exact match or substring match
                if rule.selector == selector or rule.selector in selector:
                    logger.debug(
                        "Selector should be avoided",
                        field=field_name,
                        selector=selector,
                        reason=rule.reason
                    )
                    return True
        return False

    def get_avoid_selectors_for_field(self, domain: str, field_name: str) -> List[str]:
        """Get all selectors that should be avoided for a field"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return []

        return [
            rule.selector
            for rule in rules.avoid_selectors
            if rule.field_name.lower() == field_name.lower()
        ]

    def requires_validation(self, domain: str, field_name: str) -> bool:
        """
        Check if a field requires extra validation.

        Args:
        domain: The domain being scraped
        field_name: The field being extracted

        Returns:
        True if the field requires additional validation
        """
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return False

        return any(
            rule.field_name.lower() == field_name.lower()
            for rule in rules.validation_rules
        )

    def get_validation_config(self, domain: str, field_name: str) -> Optional[Dict[str, Any]]:
        """Get validation configuration for a field"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return None

        for rule in rules.validation_rules:
            if rule.field_name.lower() == field_name.lower():
                return rule.config
        return None

    def needs_currency_check(self, domain: str, field_name: str) -> bool:
        """Check if a field needs currency detection"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return False

        return any(
            rule.field_name.lower() == field_name.lower() and rule.rule_type == "CURRENCY_CHECK"
            for rule in rules.parsing_rules
        )

    def needs_custom_parser(self, domain: str, field_name: str) -> bool:
        """Check if a field needs custom parsing"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return False

        return any(
            rule.field_name.lower() == field_name.lower() and rule.rule_type == "PARSING_ADJUSTMENT"
            for rule in rules.parsing_rules
        )

    def get_parsing_config(self, domain: str, field_name: str) -> Optional[Dict[str, Any]]:
        """Get parsing configuration for a field"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return None

        for rule in rules.parsing_rules:
            if rule.field_name.lower() == field_name.lower():
                return rule.config
        return None

    def needs_fallback(self, domain: str, field_name: str) -> bool:
        """Check if a field needs fallback extraction strategy"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return False

        return any(
            rule.field_name.lower() == field_name.lower()
            for rule in rules.fallback_rules
        )

    def get_fields_requiring_validation(self, domain: str) -> Set[str]:
        """Get all fields that require validation for a domain"""
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return set()

        return {rule.field_name for rule in rules.validation_rules}

    def get_problematic_fields(self, domain: str) -> Dict[str, List[str]]:
        """
        Get a summary of all problematic fields for a domain.

        Returns:
        Dict mapping field names to list of issue types
        """
        domain = self._normalize_domain(domain)
        rules = self._cache.get(domain)
        if not rules:
            return {}

        field_issues: Dict[str, List[str]] = {}

        for rule in rules.avoid_selectors:
            field_issues.setdefault(rule.field_name, []).append(f"avoid_selector: {rule.selector}")

        for rule in rules.validation_rules:
            field_issues.setdefault(rule.field_name, []).append("requires_validation")

        for rule in rules.parsing_rules:
            field_issues.setdefault(rule.field_name, []).append(f"parsing_issue: {rule.rule_type}")

        for rule in rules.fallback_rules:
            field_issues.setdefault(rule.field_name, []).append("needs_fallback")

        return field_issues

    def invalidate_cache(self, domain: str):
        """Invalidate cached rules for a specific domain, forcing a fresh fetch."""
        domain = domain.lower().strip()
        if domain.startswith("www."):
            domain = domain[4:]

        if domain in self._cache:
            del self._cache[domain]
            logger.info(f"Invalidated rules cache for {domain}")
        else:
            logger.debug(f"No cached rules to invalidate for {domain}")

    def invalidate_all_caches(self):
        """Invalidate all cached rules."""
        count = len(self._cache)
        self._cache.clear()
        logger.info(f"Invalidated all rules caches ({count} domains)")

    def clear_cache(self, domain: Optional[str] = None):
        """Clear the rules cache"""
        if domain:
            domain = self._normalize_domain(domain)
            self._cache.pop(domain, None)
        else:
            self._cache.clear()

    def _normalize_domain(self, domain: str) -> str:
        """Normalize domain for consistent cache keys"""
        domain = domain.lower().strip()
        if domain.startswith("www."):
            domain = domain[4:]
        return domain

    async def close(self):
        """Close the HTTP client"""
        if self._http_client:
            await self._http_client.aclose()
            self._http_client = None


# Singleton instance
_learned_rules_service: Optional[LearnedRulesService] = None


def get_learned_rules_service() -> LearnedRulesService:
    """Get the singleton LearnedRulesService instance"""
    global _learned_rules_service
    if _learned_rules_service is None:
        _learned_rules_service = LearnedRulesService()
    return _learned_rules_service


async def preload_rules_for_domain(domain: str):
    """
    Preload learned rules for a domain.
    Call this at the start of a scraping run.
    """
    service = get_learned_rules_service()
    await service.get_rules_for_domain(domain)
