"""Background learning task + retry-queue plumbing for adaptive learning."""

import asyncio
from datetime import datetime, timedelta, timezone
from typing import Dict, List

from .store import feedback_store, _feedback_lock, _queue_lock

import structlog

logger = structlog.get_logger(__name__)
# Background task for learning
async def process_learning_for_domain(domain: str, category: str):
    """
    Background task to process learning for a domain/category.

    This integrates with the LearningSystem to:
    1. Extract features from rejection patterns
    2. Train/update ML models using sklearn
    3. Generate new adaptation rules
    4. Store rules in database (via .NET API)
    5. Notify ASP.NET backend of updates
    """
    try:
        logger.info(f"Processing learning for {domain}/{category}")

        # Get patterns for this domain/category
        pattern_key = f"{domain}:{category}"
        patterns = feedback_store.patterns.get(pattern_key, [])

        if len(patterns) < 3:
            logger.debug(
                f"Insufficient patterns for learning: {len(patterns)} (need at least 3)",
                domain=domain,
                category=category
            )
            return

        logger.info(
            f"Processing {len(patterns)} patterns for learning",
            domain=domain,
            category=category
        )

        # Import here to avoid circular dependencies
        from api.semantic_routes import semantic_service

        if semantic_service is None or not semantic_service.is_initialized:
            logger.warning("Semantic service not available for learning")
            return

        learning_system = semantic_service.learning_system
        if learning_system is None:
            logger.warning("Learning system not initialized")
            return

        # Step 1: Extract features from rejection patterns
        features = _extract_features_from_patterns(patterns, domain, category)
        logger.debug(f"Extracted {len(features)} features from patterns")

        # Step 2: Prepare session data for ML training
        session_data = {
            'domain': domain,
            'category': category,
            'patterns': patterns,
            'pattern_count': len(patterns),
            'extracted_features': features,
            'urls': list({p.get('url') for p in patterns if p.get('url')})
        }

        # Performance metrics from the patterns
        performance_metrics = _calculate_performance_metrics(patterns)

        # Outcomes - what we learned about rejections
        outcomes = {
            'rejection_count': len(patterns),
            'common_reasons': _find_common_reasons(patterns),
            'affected_fields': _find_affected_fields(patterns),
            'category_distribution': _calculate_category_distribution(patterns),
            'success_rate_before': _estimate_success_rate_before(patterns),
            'expected_improvement': 0.1  # 10% improvement expected
        }

        # Step 3: Train/update ML models using the LearningSystem
        learning_results = await learning_system.learn_from_scraping_session(
            session_data=session_data,
            outcomes=outcomes,
            performance_metrics=performance_metrics
        )

        logger.info(
            f"Learning completed for {domain}/{category}",
            learning_value=learning_results.get('learning_value', 0),
            new_rules=learning_results.get('new_rules_created', 0),
            adaptations=learning_results.get('adaptations_applied', 0)
        )

        # Step 4 & 5: Store rules and notify .NET backend (via aspnet_client)
        if learning_results.get('new_rules_created', 0) > 0:
            await _notify_backend_of_learning(
                domain=domain,
                category=category,
                learning_results=learning_results,
                patterns_processed=len(patterns)
            )

        # Clear processed patterns to avoid re-learning
        async with _feedback_lock:
            feedback_store.patterns[pattern_key] = []

    except Exception as e:
        logger.error(f"Error in learning task for {domain}/{category}: {e}", exc_info=True)


def _extract_features_from_patterns(
    patterns: list,
    domain: str,
    category: str
) -> dict:
    """Extract ML features from rejection patterns."""
    features = {
        'domain_features': {
            'domain': domain,
            'pattern_count': len(patterns),
            'time_span_days': 0,
            'unique_urls': 0
        },
        'category_features': {
            'category': category,
            'severity_distribution': {},
            'common_elements': []
        },
        'field_features': {},
        'timing_features': {}
    }

    try:
        # Time span analysis
        timestamps = []
        for p in patterns:
            ts = p.get('timestamp')
            if ts:
                try:
                    if isinstance(ts, str):
                        timestamps.append(datetime.fromisoformat(ts.replace('Z', '+00:00')))
                    elif isinstance(ts, datetime):
                        timestamps.append(ts)
                except (ValueError, TypeError) as e:
                    logger.debug(f"Failed to parse timestamp '{ts}': {e}")

        if timestamps:
            min_ts = min(timestamps)
            max_ts = max(timestamps)
            features['domain_features']['time_span_days'] = (max_ts - min_ts).days

        # Unique URLs
        urls = {p.get('url') for p in patterns if p.get('url')}
        features['domain_features']['unique_urls'] = len(urls)

        # Severity distribution
        severities = [p.get('severity', 'unknown') for p in patterns]
        for sev in set(severities):
            features['category_features']['severity_distribution'][sev] = severities.count(sev)

        # Affected fields analysis
        all_elements = []
        for p in patterns:
            elements = p.get('affected_elements', [])
            if elements:
                for el in elements:
                    field_name = el.get('field_name') or el.get('fieldName', '')
                    if field_name:
                        all_elements.append(field_name)
                        if field_name not in features['field_features']:
                            features['field_features'][field_name] = {'count': 0, 'confidence_avg': 0}
                        features['field_features'][field_name]['count'] += 1
                        conf = el.get('confidence', 0)
                        if conf:
                            # Running average
                            prev_count = features['field_features'][field_name]['count'] - 1
                            prev_avg = features['field_features'][field_name]['confidence_avg']
                            features['field_features'][field_name]['confidence_avg'] = (
                                (prev_avg * prev_count + conf) / features['field_features'][field_name]['count']
                            )

        # Common elements (fields appearing in >50% of patterns)
        if all_elements:
            from collections import Counter
            field_counts = Counter(all_elements)
            threshold = len(patterns) * 0.5
            features['category_features']['common_elements'] = [
                f for f, c in field_counts.items() if c >= threshold
            ]

    except Exception as e:
        logger.warning(f"Error extracting features: {e}")

    return features


def _calculate_performance_metrics(patterns: list) -> dict:
    """Calculate performance metrics from patterns for ML training."""
    metrics = {
        'extraction_accuracy': 0.0,
        'rejection_rate': 0.0,
        'processing_time_avg': 0.0,
        'confidence_avg': 0.0,
        'quality_score': 0.0
    }

    try:
        total_patterns = len(patterns)
        if total_patterns == 0:
            return metrics

        # Calculate average confidence from affected elements
        confidences = []
        for p in patterns:
            elements = p.get('affected_elements', [])
            for el in elements:
                conf = el.get('confidence', 0)
                if conf:
                    confidences.append(conf)

        if confidences:
            metrics['confidence_avg'] = sum(confidences) / len(confidences)
            # Lower confidence indicates extraction issues
            metrics['extraction_accuracy'] = metrics['confidence_avg']

        # Rejection patterns indicate need for improvement
        metrics['rejection_rate'] = 1.0  # All patterns are rejections
        metrics['quality_score'] = 1 - metrics['rejection_rate']

    except Exception as e:
        logger.warning(f"Error calculating metrics: {e}")

    return metrics


def _find_common_reasons(patterns: list) -> list:
    """Find common rejection reasons."""
    reasons = []
    for p in patterns:
        reason = p.get('reason')
        if reason:
            reasons.append(reason)

    if not reasons:
        return []

    from collections import Counter
    counter = Counter(reasons)
    return [r for r, _ in counter.most_common(5)]


def _find_affected_fields(patterns: list) -> list:
    """Find commonly affected fields."""
    fields = []
    for p in patterns:
        elements = p.get('affected_elements', [])
        for el in elements:
            field_name = el.get('field_name') or el.get('fieldName')
            if field_name and el.get('was_affected', el.get('wasAffected', False)):
                fields.append(field_name)

    if not fields:
        return []

    from collections import Counter
    counter = Counter(fields)
    return [f for f, _ in counter.most_common(10)]


def _calculate_category_distribution(patterns: list) -> dict:
    """Calculate distribution of rejection categories."""
    categories = [p.get('rejection_category', 'other') for p in patterns]
    from collections import Counter
    counter = Counter(categories)
    total = len(categories)
    return {cat: count / total for cat, count in counter.items()} if total > 0 else {}


def _estimate_success_rate_before(patterns: list) -> float:
    """Estimate success rate before learning."""
    # If we have rejection patterns, the success rate was less than 100%
    # Estimate based on the ratio of rejections we're seeing
    return 0.7  # Assume 70% success rate before learning


# Queue for failed callbacks that need retry
_failed_callback_queue: List[Dict] = []
_MAX_RETRY_QUEUE_SIZE = 100
_MAX_RETRIES = 3


async def _notify_backend_of_learning(
    domain: str,
    category: str,
    learning_results: dict,
    patterns_processed: int
):
    """
    Notify ASP.NET backend of completed learning with retry mechanism.

    If the callback fails, it's queued for retry. The queue is processed
    on subsequent calls.
    """
    # First, try to process any queued failed callbacks
    await _process_retry_queue()

    callback_data = {
        'domain': domain,
        'category': category,
        'learning_value': learning_results.get('learning_value', 0),
        'new_rules_created': learning_results.get('new_rules_created', 0),
        'adaptations_applied': learning_results.get('adaptations_applied', 0),
        'patterns_processed': patterns_processed,
        'expected_improvement': learning_results.get('performance_improvement', 0),
        'timestamp': datetime.now(timezone.utc).isoformat(),
        '_retry_count': 0
    }

    success = await _send_learning_callback_with_retry(callback_data)

    if not success:
        # Add to retry queue
        await _queue_failed_callback(callback_data)


async def _send_learning_callback_with_retry(callback_data: dict, max_retries: int = 3) -> bool:
    """
    Send learning callback with exponential backoff retry.

    Returns True if successful, False otherwise.
    """
    for attempt in range(max_retries):
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config

            config = get_config().service_urls

            if not config.backend_url:
                logger.warning("No backend URL configured for learning notification")
                return False

            client = get_aspnet_client()

            # Remove internal retry count before sending
            send_data = {k: v for k, v in callback_data.items() if not k.startswith('_')}

            success = await client.send_learning_callback(send_data)

            if success:
                logger.info(
                    f"Notified backend of learning completion (attempt {attempt + 1})",
                    extra={
                        'domain': callback_data.get('domain'),
                        'category': callback_data.get('category'),
                        'learning_value': callback_data.get('learning_value', 0)
                    }
                )
                return True
            else:
                logger.warning(
                    f"Learning callback returned failure (attempt {attempt + 1}/{max_retries})",
                    extra={'domain': callback_data.get('domain')}
                )

        except Exception as e:
            logger.warning(
                f"Learning callback attempt {attempt + 1}/{max_retries} failed: {e}",
                extra={'domain': callback_data.get('domain')}
            )

        # Exponential backoff: 1s, 2s, 4s
        if attempt < max_retries - 1:
            delay = 2 ** attempt
            await asyncio.sleep(delay)

    logger.error(
        f"Learning callback failed after {max_retries} attempts",
        extra={
            'domain': callback_data.get('domain'),
            'category': callback_data.get('category')
        }
    )
    return False


async def _queue_failed_callback(callback_data: dict):
    """Add a failed callback to the retry queue."""
    async with _queue_lock:
        # Increment retry count
        callback_data['_retry_count'] = callback_data.get('_retry_count', 0) + 1
        callback_data['_queued_at'] = datetime.now(timezone.utc).isoformat()

        # Only queue if we haven't exceeded max retries
        if callback_data['_retry_count'] <= _MAX_RETRIES:
            # Limit queue size
            if len(_failed_callback_queue) >= _MAX_RETRY_QUEUE_SIZE:
                # Remove oldest item
                _failed_callback_queue.pop(0)
                logger.warning("Learning callback retry queue full, dropped oldest item")

            _failed_callback_queue.append(callback_data)
            logger.info(
                f"Queued learning callback for retry ({callback_data['_retry_count']}/{_MAX_RETRIES})",
                extra={
                    'domain': callback_data.get('domain'),
                    'queue_size': len(_failed_callback_queue)
                }
            )
        else:
            logger.error(
                "Learning callback exceeded max retries, discarding",
                extra={
                    'domain': callback_data.get('domain'),
                    'category': callback_data.get('category')
                }
            )


async def _process_retry_queue():
    """Process any queued failed callbacks."""
    async with _queue_lock:
        if not _failed_callback_queue:
            return

        # Process up to 5 items from the queue
        items_to_process = min(5, len(_failed_callback_queue))
        items_to_retry = []
        processed = []

        for _ in range(items_to_process):
            if not _failed_callback_queue:
                break

            callback_data = _failed_callback_queue.pop(0)

            # Check if queued item is too old (> 1 hour)
            queued_at = callback_data.get('_queued_at')
            if queued_at:
                try:
                    queued_time = datetime.fromisoformat(queued_at)
                    if datetime.now(timezone.utc) - queued_time > timedelta(hours=1):
                        logger.warning(
                            "Discarding stale queued learning callback",
                            extra={'domain': callback_data.get('domain')}
                        )
                        continue
                except (ValueError, TypeError) as e:
                    logger.debug(f"Failed to parse queued_at timestamp '{queued_at}': {e}")

            items_to_retry.append(callback_data)

    # Process items outside the lock to avoid holding it during network calls
    for callback_data in items_to_retry:
        success = await _send_learning_callback_with_retry(callback_data, max_retries=1)

        if not success and callback_data['_retry_count'] < _MAX_RETRIES:
            # Re-queue for later retry
            callback_data['_retry_count'] += 1
            async with _queue_lock:
                _failed_callback_queue.append(callback_data)

        processed.append(callback_data.get('domain'))

    if processed:
        async with _queue_lock:
            remaining = len(_failed_callback_queue)
        logger.debug(
            f"Processed {len(processed)} items from retry queue",
            extra={'remaining_queue_size': remaining}
        )
