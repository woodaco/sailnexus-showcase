"""
Visited URL Service - Persistent URL Tracking for Scraping

Tracks URL scraping status, attempts, successes, and failures in Qdrant.
Prevents re-scraping of successful URLs and implements intelligent retry logic.
"""

import hashlib
from typing import Dict, List, Optional, Tuple, Any
from datetime import datetime, timedelta, timezone
from enum import Enum

from utils.data_utils import extract_domain

# Bounds for tracking metadata
_ERROR_MESSAGE_MAX_LEN = 500
_ERROR_HISTORY_MAX_ENTRIES = 5
_DEFAULT_PRIORITY_SCORE = 0.5
_STALE_LOCK_HOURS = 1
_SECONDS_PER_HOUR = 3600

import structlog

logger = structlog.get_logger(__name__)
from qdrant_client.models import PointStruct, Filter, FieldCondition, MatchValue, DatetimeRange
from qdrant_client.http.exceptions import ResponseHandlingException, UnexpectedResponse

# Qdrant client raises these on RPC/HTTP failure.
_QDRANT_ERRORS = (ResponseHandlingException, UnexpectedResponse, ConnectionError, OSError)


class URLStatus(Enum):
    """URL scraping status states"""
    DISCOVERED = "discovered"      # Found but not yet attempted
    IN_PROGRESS = "in_progress"    # Currently being scraped
    SUCCESS = "success"            # Successfully scraped
    FAILED = "failed"              # Failed, will retry based on policy
    EXHAUSTED = "exhausted"        # Max retries reached, no more attempts


class VisitedURLService:
    """
    Service for persistent URL tracking with status management and retry logic.
    Prevents duplicate scraping and implements intelligent retry policies.
    """

    # Retry policy: exponential backoff delays in seconds
    RETRY_DELAYS = [
        3600,      # 1 hour (attempt 2)
        3600,      # 1 hour (attempt 3)
        7200,      # 2 hours (attempt 4)
        14400,     # 4 hours (attempt 5)
        86400      # 24 hours (attempt 6)
    ]

    MAX_ATTEMPTS = 6  # After 6 attempts, mark as EXHAUSTED
    RESCRAPE_THRESHOLD_DAYS = 7  # Re-scrape successful URLs after 7 days

    def __init__(self, vector_service=None):
        """Initialize visited URL service"""
        self.vector_service = vector_service
        self.collection_name = 'visited_urls'
        self._initialized = False

        # Statistics
        self.stats = {
            'urls_tracked': 0,
            'successful_scrapes': 0,
            'failed_scrapes': 0,
            'retries_scheduled': 0,
            'exhausted_urls': 0,
            'duplicates_prevented': 0
        }

    async def initialize(self) -> bool:
        """Initialize the service and ensure collection exists"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                logger.warning("Vector service or Qdrant client not available - visited URL tracking disabled")
                return False

            # Ensure visited_urls collection exists (without vector - pure key-value)
            try:
                await self.vector_service.qdrant_client.get_collection(self.collection_name)
                logger.info(f"Collection {self.collection_name} already exists")
            except _QDRANT_ERRORS:
                # Collection doesn't exist, but we'll let vector_service handle creation
                logger.info(f"Collection {self.collection_name} will be created by vector service")

            self._initialized = True
            logger.info("Visited URL service initialized successfully")
            return True

        except (*_QDRANT_ERRORS, AttributeError) as e:
            logger.error(f"Failed to initialize visited URL service: {e}")
            return False

    def _url_to_hash(self, url: str) -> str:
        """Convert URL to hash for use as point ID"""
        return hashlib.md5(url.encode()).hexdigest()

    def _calculate_next_retry(self, attempt: int) -> Optional[datetime]:
        """Calculate next retry time based on attempt number"""
        if attempt >= self.MAX_ATTEMPTS:
            return None  # Will mark as EXHAUSTED

        # Get delay for this attempt (use last delay if beyond array bounds)
        delay_index = min(attempt - 1, len(self.RETRY_DELAYS) - 1)
        delay_seconds = self.RETRY_DELAYS[delay_index]

        return datetime.now(timezone.utc) + timedelta(seconds=delay_seconds)

    async def should_scrape_url(self, url: str) -> Tuple[bool, str]:
        """
        Determine if a URL should be scraped based on its current status.

        Returns:
        Tuple of (should_scrape: bool, reason: str)
        """
        if not self._initialized or not self.vector_service:
            # If service not initialized, allow scraping (degraded mode)
            return True, "Service not initialized - allowing scrape"

        try:
            # Get current URL status
            url_status = await self.get_url_status(url)

            if not url_status:
                # URL not in database - new URL, allow scraping
                return True, "New URL - first scrape"

            status = url_status.get('status')

            if status == URLStatus.DISCOVERED.value:
                # Newly discovered, never attempted
                return True, "Discovered but not yet attempted"

            if status == URLStatus.IN_PROGRESS.value:
                # Currently being scraped by another process/thread
                # Check if it's been in progress too long (stale lock)
                last_attempt_str = url_status.get('last_attempt_at')
                if last_attempt_str:
                    try:
                        last_attempt = datetime.fromisoformat(last_attempt_str)
                        time_since_attempt = datetime.now(timezone.utc) - last_attempt
                        if time_since_attempt > timedelta(hours=_STALE_LOCK_HOURS):
                            # Stale lock - been in progress for over an hour
                            return True, "Stale lock detected - allowing re-attempt"
                    except (ValueError, TypeError) as e:
                        logger.debug(f"Failed to parse last_attempt timestamp: {e}")

                return False, "Currently being scraped"

            if status == URLStatus.SUCCESS.value:
                # Successfully scraped - check if it's stale
                last_success_str = url_status.get('last_success_at')
                if last_success_str:
                    try:
                        last_success = datetime.fromisoformat(last_success_str)
                        days_since_success = (datetime.now(timezone.utc) - last_success).days

                        if days_since_success >= self.RESCRAPE_THRESHOLD_DAYS:
                            return True, f"Stale success ({days_since_success} days old) - re-scraping"
                        else:
                            self.stats['duplicates_prevented'] += 1
                            return False, f"Recently scraped successfully ({days_since_success} days ago)"
                    except (ValueError, TypeError) as e:
                        logger.debug(f"Failed to parse last_success timestamp: {e}")

                # No timestamp or parse error - assume recent
                return False, "Recently scraped successfully"

            if status == URLStatus.FAILED.value:
                # Failed scrape - check if retry time reached
                next_retry_str = url_status.get('next_retry_at')
                if next_retry_str:
                    try:
                        next_retry = datetime.fromisoformat(next_retry_str)
                        if datetime.now(timezone.utc) >= next_retry:
                            return True, f"Retry time reached (attempt {url_status.get('crawl_attempts', 0) + 1})"
                        else:
                            time_until_retry = next_retry - datetime.now(timezone.utc)
                            hours_until_retry = time_until_retry.total_seconds() / _SECONDS_PER_HOUR
                            return False, f"Waiting for retry ({hours_until_retry:.1f} hours remaining)"
                    except (ValueError, TypeError) as e:
                        logger.debug(f"Failed to parse next_retry timestamp: {e}")

                # No retry time set or parse error - allow retry
                return True, "Failed URL ready for retry"

            if status == URLStatus.EXHAUSTED.value:
                # Max retries reached - don't scrape
                attempts = url_status.get('crawl_attempts', 0)
                return False, f"Max retries exhausted ({attempts} attempts)"

            # Unknown status - allow scraping
            return True, f"Unknown status '{status}' - allowing scrape"

        except (*_QDRANT_ERRORS, KeyError, ValueError) as e:
            logger.error(f"Error checking if should scrape URL {url}: {e}")
            # On error, allow scraping (fail open)
            return True, f"Error checking status - allowing scrape: {e}"

    async def mark_url_discovered(self, url: str, metadata: Dict[str, Any]) -> bool:
        """
        Mark a URL as discovered (initial state).

        Args:
        url: The URL to mark
        metadata: URL metadata (category, priority_score, etc.)
        """
        if not self._initialized or not self.vector_service:
            return False

        try:
            url_hash = self._url_to_hash(url)
            domain = extract_domain(url, strip_www=False)
            current_time = datetime.now(timezone.utc).isoformat()

            # Check if URL already exists
            existing = await self.get_url_status(url)
            if existing:
                # URL already tracked - don't overwrite
                return True

            point = PointStruct(
                id=url_hash,
                vector=[0.0],  # Dummy vector since this is key-value storage
                payload={
                    'url': url,
                    'url_hash': url_hash,
                    'domain': domain,
                    'status': URLStatus.DISCOVERED.value,
                    'category': metadata.get('category', 'unknown'),
                    'priority_score': metadata.get('priority_score', _DEFAULT_PRIORITY_SCORE),

                    # Attempt tracking
                    'crawl_attempts': 0,
                    'max_attempts': self.MAX_ATTEMPTS,
                    'last_attempt_at': None,
                    'next_retry_at': None,

                    # Success tracking
                    'first_success_at': None,
                    'last_success_at': None,
                    'success_count': 0,

                    # Failure tracking
                    'failure_count': 0,
                    'last_error': None,
                    'error_history': [],

                    # Quality metrics
                    'avg_quality_score': 0.0,
                    'items_extracted': 0,

                    # Metadata
                    'discovered_at': current_time,
                    'created_at': current_time,
                    'updated_at': current_time,
                    'data_type': 'visited_url'
                }
            )

            await self.vector_service.qdrant_client.upsert(
                collection_name=self.collection_name,
                points=[point]
            )

            self.stats['urls_tracked'] += 1
            logger.debug(f"Marked URL as discovered: {url}")
            return True

        except (*_QDRANT_ERRORS, KeyError, ValueError) as e:
            logger.error(f"Failed to mark URL as discovered {url}: {e}")
            return False

    async def mark_url_in_progress(self, url: str, metadata: Dict[str, Any] = None) -> bool:
        """
        Mark a URL as currently being scraped.

        Args:
        url: The URL being scraped
        metadata: Optional additional metadata
        """
        if not self._initialized or not self.vector_service:
            return False

        try:
            # Get current status
            current_status = await self.get_url_status(url)

            if not current_status:
                # URL not in DB - create it as discovered first
                if metadata:
                    await self.mark_url_discovered(url, metadata)
                    current_status = await self.get_url_status(url)
                else:
                    # No metadata available - create minimal entry
                    current_status = {
                        'category': 'unknown',
                        'priority_score': _DEFAULT_PRIORITY_SCORE,
                        'crawl_attempts': 0,
                        'error_history': []
                    }

            # Update to in_progress status
            url_hash = self._url_to_hash(url)
            current_time = datetime.now(timezone.utc).isoformat()

            updated_payload = {
                **current_status,
                'status': URLStatus.IN_PROGRESS.value,
                'crawl_attempts': current_status.get('crawl_attempts', 0) + 1,
                'last_attempt_at': current_time,
                'updated_at': current_time
            }

            point = PointStruct(
                id=url_hash,
                vector=[0.0],
                payload=updated_payload
            )

            await self.vector_service.qdrant_client.upsert(
                collection_name=self.collection_name,
                points=[point]
            )

            logger.debug(f"Marked URL as in progress: {url} (attempt {updated_payload['crawl_attempts']})")
            return True

        except (*_QDRANT_ERRORS, KeyError, ValueError) as e:
            logger.error(f"Failed to mark URL as in progress {url}: {e}")
            return False

    async def mark_url_success(self, url: str, quality_score: float = 0.0, items_extracted: int = 0) -> bool:
        """
        Mark a URL as successfully scraped.

        Args:
        url: The URL that was scraped
        quality_score: Quality score of extracted data
        items_extracted: Number of items extracted
        """
        if not self._initialized or not self.vector_service:
            return False

        try:
            # Get current status
            current_status = await self.get_url_status(url)

            if not current_status:
                logger.warning(f"Marking URL as success but not found in DB: {url}")
                return False

            url_hash = self._url_to_hash(url)
            current_time = datetime.now(timezone.utc).isoformat()

            # Calculate updated average quality score
            prev_success_count = current_status.get('success_count', 0)
            prev_avg_quality = current_status.get('avg_quality_score', 0.0)
            new_success_count = prev_success_count + 1

            if prev_success_count == 0:
                new_avg_quality = quality_score
            else:
                new_avg_quality = ((prev_avg_quality * prev_success_count) + quality_score) / new_success_count

            # Update payload
            updated_payload = {
                **current_status,
                'status': URLStatus.SUCCESS.value,
                'success_count': new_success_count,
                'first_success_at': current_status.get('first_success_at') or current_time,
                'last_success_at': current_time,
                'avg_quality_score': new_avg_quality,
                'items_extracted': items_extracted,
                'updated_at': current_time,
                # Clear retry time on success
                'next_retry_at': None,
                'last_error': None
            }

            point = PointStruct(
                id=url_hash,
                vector=[0.0],
                payload=updated_payload
            )

            await self.vector_service.qdrant_client.upsert(
                collection_name=self.collection_name,
                points=[point]
            )

            self.stats['successful_scrapes'] += 1
            logger.info(f"✅ Marked URL as success: {url} (quality: {quality_score:.2f}, items: {items_extracted})")
            return True

        except (*_QDRANT_ERRORS, KeyError, ValueError, ArithmeticError) as e:
            logger.error(f"Failed to mark URL as success {url}: {e}")
            return False

    async def mark_url_failed(self, url: str, error: str) -> bool:
        """
        Mark a URL as failed with error information and schedule retry.

        Args:
        url: The URL that failed
        error: Error message
        """
        if not self._initialized or not self.vector_service:
            return False

        try:
            # Get current status
            current_status = await self.get_url_status(url)

            if not current_status:
                logger.warning(f"Marking URL as failed but not found in DB: {url}")
                return False

            url_hash = self._url_to_hash(url)
            current_time = datetime.now(timezone.utc).isoformat()

            crawl_attempts = current_status.get('crawl_attempts', 0)
            failure_count = current_status.get('failure_count', 0) + 1
            error_history = current_status.get('error_history', [])

            # Add error to history (keep last 5)
            error_history.append({
                'timestamp': current_time,
                'error': error[:_ERROR_MESSAGE_MAX_LEN]  # Truncate long errors
            })
            error_history = error_history[-_ERROR_HISTORY_MAX_ENTRIES:]  # Keep only last N

            # Determine status and next retry
            if crawl_attempts >= self.MAX_ATTEMPTS:
                new_status = URLStatus.EXHAUSTED.value
                next_retry_at = None
                self.stats['exhausted_urls'] += 1
                logger.warning(f"❌ URL exhausted after {crawl_attempts} attempts: {url}")
            else:
                new_status = URLStatus.FAILED.value
                next_retry = self._calculate_next_retry(crawl_attempts)
                next_retry_at = next_retry.isoformat() if next_retry else None
                self.stats['retries_scheduled'] += 1

                if next_retry:
                    time_until_retry = next_retry - datetime.now(timezone.utc)
                    hours_until_retry = time_until_retry.total_seconds() / _SECONDS_PER_HOUR
                    logger.info(f"⏰ URL failed, will retry in {hours_until_retry:.1f} hours: {url}")

            # Update payload
            updated_payload = {
                **current_status,
                'status': new_status,
                'failure_count': failure_count,
                'last_error': error[:_ERROR_MESSAGE_MAX_LEN],
                'error_history': error_history,
                'next_retry_at': next_retry_at,
                'updated_at': current_time
            }

            point = PointStruct(
                id=url_hash,
                vector=[0.0],
                payload=updated_payload
            )

            await self.vector_service.qdrant_client.upsert(
                collection_name=self.collection_name,
                points=[point]
            )

            self.stats['failed_scrapes'] += 1
            return True

        except (*_QDRANT_ERRORS, KeyError, ValueError) as e:
            logger.error(f"Failed to mark URL as failed {url}: {e}")
            return False

    async def get_url_status(self, url: str) -> Optional[Dict[str, Any]]:
        """
        Get complete status for a URL.

        Returns:
        Dict with URL status and metadata, or None if not found
        """
        if not self._initialized or not self.vector_service:
            return None

        try:
            url_hash = self._url_to_hash(url)

            # Retrieve point from Qdrant
            points = await self.vector_service.qdrant_client.retrieve(
                collection_name=self.collection_name,
                ids=[url_hash]
            )

            if points and len(points) > 0:
                return points[0].payload

            return None

        except _QDRANT_ERRORS as e:
            logger.debug(f"URL not found or error retrieving status for {url}: {e}")
            return None

    async def get_retry_candidates(self, limit: int = 100) -> List[Dict[str, Any]]:
        """
        Get URLs that are ready for retry (FAILED status with retry time reached).

        Args:
        limit: Maximum number of URLs to return

        Returns:
        List of URL status dicts ready for retry
        """
        if not self._initialized or not self.vector_service:
            return []

        try:
            current_time = datetime.now(timezone.utc)

            # Query for FAILED status with next_retry_at <= current_time.
            # ``next_retry_at`` is stored as an ISO datetime string, so we
            # must use ``DatetimeRange`` here, not the numeric ``Range``.
            scroll_result = await self.vector_service.qdrant_client.scroll(
                collection_name=self.collection_name,
                scroll_filter=Filter(
                    must=[
                        FieldCondition(
                            key="status",
                            match=MatchValue(value=URLStatus.FAILED.value)
                        ),
                        FieldCondition(
                            key="next_retry_at",
                            range=DatetimeRange(lte=current_time)
                        )
                    ]
                ),
                limit=limit,
                with_payload=True
            )

            if scroll_result and scroll_result[0]:
                return [point.payload for point in scroll_result[0]]

            return []

        except _QDRANT_ERRORS as e:
            logger.error(f"Failed to get retry candidates: {e}")
            return []

    async def get_stale_urls(self, days: int = 30, limit: int = 100) -> List[Dict[str, Any]]:
        """
        Get successfully scraped URLs that are past the re-scrape threshold.

        Args:
        days: Number of days threshold for staleness
        limit: Maximum number of URLs to return

        Returns:
        List of stale URL status dicts
        """
        if not self._initialized or not self.vector_service:
            return []

        try:
            threshold_date = datetime.now(timezone.utc) - timedelta(days=days)

            # Query for SUCCESS status with last_success_at older than threshold.
            # ``last_success_at`` is stored as an ISO datetime string, so we
            # must use ``DatetimeRange`` here, not the numeric ``Range``.
            scroll_result = await self.vector_service.qdrant_client.scroll(
                collection_name=self.collection_name,
                scroll_filter=Filter(
                    must=[
                        FieldCondition(
                            key="status",
                            match=MatchValue(value=URLStatus.SUCCESS.value)
                        ),
                        FieldCondition(
                            key="last_success_at",
                            range=DatetimeRange(lte=threshold_date)
                        )
                    ]
                ),
                limit=limit,
                with_payload=True
            )

            if scroll_result and scroll_result[0]:
                return [point.payload for point in scroll_result[0]]

            return []

        except _QDRANT_ERRORS as e:
            logger.error(f"Failed to get stale URLs: {e}")
            return []

    async def get_statistics(self) -> Dict[str, Any]:
        """Get service statistics"""
        if not self._initialized or not self.vector_service:
            return {
                'initialized': False,
                'error': 'Service not initialized'
            }

        try:
            # Get counts by status
            status_counts = {}
            for status in URLStatus:
                scroll_result = await self.vector_service.qdrant_client.scroll(
                    collection_name=self.collection_name,
                    scroll_filter=Filter(
                        must=[
                            FieldCondition(
                                key="status",
                                match=MatchValue(value=status.value)
                            )
                        ]
                    ),
                    limit=1,  # Just need count
                    with_payload=False
                )
                status_counts[status.value] = len(scroll_result[0]) if scroll_result and scroll_result[0] else 0

            return {
                'initialized': True,
                'collection_name': self.collection_name,
                'status_counts': status_counts,
                'runtime_stats': self.stats,
                'retry_policy': {
                    'max_attempts': self.MAX_ATTEMPTS,
                    'retry_delays_seconds': self.RETRY_DELAYS,
                    'rescrape_threshold_days': self.RESCRAPE_THRESHOLD_DAYS
                }
            }

        except _QDRANT_ERRORS as e:
            logger.error(f"Failed to get statistics: {e}")
            return {
                'initialized': True,
                'error': str(e),
                'runtime_stats': self.stats
            }


# Global instance (will be created by dependency injection)
visited_url_service = None


def get_visited_url_service() -> VisitedURLService:
    """Get the global visited URL service instance"""
    global visited_url_service
    if visited_url_service is None:
        from services.vector_service import get_vector_service
        visited_url_service = VisitedURLService(get_vector_service())
    return visited_url_service


async def initialize_visited_url_service() -> bool:
    """Initialize the visited URL service at startup"""
    service = get_visited_url_service()
    return await service.initialize()
