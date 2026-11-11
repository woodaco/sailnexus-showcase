"""Feature extraction: pulls website / content / temporal / market /
performance feature dicts out of session data. Also owns helper utilities
(`_extract_price`, `_get_seasonal_factor`) and the `_create_learning_event`
factory used by the orchestrator.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import hashlib
import logging
import statistics
import time
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import LearningEvent


class FeatureExtractionMixin:
    """Feature extraction: pulls website / content / temporal / market /"""

    async def _extract_features(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """Extract features for learning"""
        
        features = {}
        
        # Apply all feature extractors
        for extractor_name, extractor_func in self.feature_extractors.items():
            try:
                extractor_features = await extractor_func(session_data, outcomes, performance_metrics)
                features[extractor_name] = extractor_features
            except Exception as e:
                logger.debug(f"Feature extractor {extractor_name} failed: {e}")
                features[extractor_name] = {}
        
        return features
    
    async def _extract_website_features(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """Extract website-specific features"""
        
        features = {}
        
        # Website complexity
        features['javascript_heavy'] = session_data.get('site_analysis', {}).get('javascript_heavy', False)
        features['dynamic_content'] = session_data.get('site_analysis', {}).get('dynamic_content', False)
        features['page_load_time'] = performance_metrics.get('page_load_time_ms', 0) / 1000
        
        # Content structure
        features['content_density'] = len(session_data.get('content', '')) / max(1, len(session_data.get('urls', [1])))
        features['navigation_complexity'] = session_data.get('site_analysis', {}).get('navigation_complexity', 'medium')
        
        # Domain characteristics
        urls = session_data.get('urls', [])
        if urls:
            from urllib.parse import urlparse
            domains = list(set(urlparse(url).netloc for url in urls))
            features['unique_domains'] = len(domains)
            features['domain_diversity'] = len(domains) / len(urls)
        
        return features
    
    async def _extract_content_features(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """Extract content-specific features"""
        
        features = {}
        
        extracted_items = outcomes.get('extracted_data', [])
        
        if extracted_items:
            # Content quality metrics
            quality_scores = [item.get('_quality_score', 0) for item in extracted_items]
            features['avg_quality_score'] = statistics.mean(quality_scores)
            features['quality_variance'] = statistics.variance(quality_scores) if len(quality_scores) > 1 else 0
            
            # Content completeness
            features['content_completeness'] = sum(1 for item in extracted_items 
                                                  if all(item.get(field) for field in ['price', 'make', 'model'])) / len(extracted_items)
            
            # Content diversity
            boat_types = [item.get('boat_type', 'unknown') for item in extracted_items]
            features['content_diversity'] = len(set(boat_types)) / len(boat_types)
        
        return features
    
    async def _extract_temporal_features(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """Extract time-based features"""
        
        features = {}
        
        # Time of day/week effects
        now = datetime.now(timezone.utc)
        features['hour_of_day'] = now.hour
        features['day_of_week'] = now.weekday()
        features['is_weekend'] = now.weekday() >= 5
        
        # Seasonal factors
        features['month'] = now.month
        features['quarter'] = (now.month - 1) // 3 + 1
        features['seasonal_factor'] = self._get_seasonal_factor(now.month)
        
        # Processing time features
        features['processing_time_ms'] = performance_metrics.get('processing_time_ms', 0)
        features['time_per_item'] = (performance_metrics.get('processing_time_ms', 0) / 
                                   max(1, len(outcomes.get('extracted_data', [1]))))
        
        return features
    
    async def _extract_market_features(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """Extract market-specific features"""
        
        features = {}
        
        extracted_items = outcomes.get('extracted_data', [])
        
        if extracted_items:
            # Price distribution
            prices = [self._extract_price(item) for item in extracted_items if self._extract_price(item)]
            if prices:
                features['avg_price'] = statistics.mean(prices)
                features['median_price'] = statistics.median(prices)
                features['price_range'] = max(prices) - min(prices)
            
            # Geographic distribution
            locations = [item.get('location', 'unknown') for item in extracted_items]
            features['geographic_diversity'] = len(set(locations)) / len(locations)
            
            # Market segment analysis
            features['luxury_ratio'] = sum(1 for price in prices if price > 200000) / len(prices) if prices else 0
            features['budget_ratio'] = sum(1 for price in prices if price < 50000) / len(prices) if prices else 0
        
        return features
    
    async def _extract_performance_features(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> Dict[str, Any]:
        """Extract performance-specific features"""
        
        features = {}
        
        # Success metrics
        features['success_rate'] = 1.0 if outcomes.get('success', False) else 0.0
        features['extraction_efficiency'] = (len(outcomes.get('extracted_data', [])) / 
                                           max(1, len(session_data.get('urls', [1]))))
        
        # Resource utilization
        features['memory_usage'] = performance_metrics.get('memory_usage_mb', 0)
        features['cpu_utilization'] = performance_metrics.get('cpu_usage_percent', 0)
        
        # Error rates
        features['error_count'] = len(outcomes.get('errors', []))
        features['warning_count'] = len(outcomes.get('warnings', []))
        features['error_rate'] = features['error_count'] / max(1, len(session_data.get('urls', [1])))
        
        return features
    
    # Helper methods and utilities
    
    def _extract_price(self, item: Dict[str, Any]) -> Optional[float]:
        """Extract price from item data"""
        for field in ['price', 'asking_price', 'list_price', 'value']:
            value = item.get(field)
            if value is not None:
                try:
                    if isinstance(value, str):
                        clean_value = ''.join(c for c in value if c.isdigit() or c == '.')
                        if clean_value:
                            return float(clean_value)
                    else:
                        return float(value)
                except (ValueError, TypeError):
                    continue
        return None
    
    def _get_seasonal_factor(self, month: int) -> float:
        """Get seasonal factor for boat market"""
        seasonal_factors = {
            1: 0.7, 2: 0.8, 3: 1.0, 4: 1.2, 5: 1.3, 6: 1.4,
            7: 1.5, 8: 1.4, 9: 1.2, 10: 1.0, 11: 0.8, 12: 0.7
        }
        return seasonal_factors.get(month, 1.0)
    
    async def _create_learning_event(
        self,
        session_data: Dict[str, Any],
        outcomes: Dict[str, Any],
        performance_metrics: Dict[str, float]
    ) -> LearningEvent:
        """Create a learning event from session data"""
        
        event_id = hashlib.md5(
            f"{session_data}_{outcomes}_{time.time()}".encode()
        ).hexdigest()[:16]
        
        return LearningEvent(
            event_id=event_id,
            event_type='scraping_session',
            context=session_data,
            action_taken=session_data.get('strategy', {}),
            outcome=outcomes,
            performance_metrics=performance_metrics,
            timestamp=datetime.now(timezone.utc),
            success=outcomes.get('success', False),
            learning_value=0.0  # Will be calculated later
        )
    
    async def _extract_pattern_features(self, event: LearningEvent) -> Optional[List[float]]:
        """Extract numeric features from a learning event for pattern analysis."""
        try:
            features = []

            # Performance metrics
            if event.performance_metrics:
                features.extend([
                    float(event.performance_metrics.get('extraction_accuracy', 0.5)),
                    float(event.performance_metrics.get('processing_time', 1.0)),
                    float(event.performance_metrics.get('success_rate', 0.5)),
                    float(event.performance_metrics.get('quality_score', 0.5))
                ])
            else:
                features.extend([0.5, 1.0, 0.5, 0.5])

            # Temporal features
            if event.timestamp:
                features.append(event.timestamp.hour / 24.0)
                features.append(event.timestamp.weekday() / 7.0)
            else:
                features.extend([0.5, 0.5])

            # Success flag
            features.append(1.0 if event.success else 0.0)

            # Context features
            context = event.context or {}
            features.append(1.0 if context.get('javascript_heavy') else 0.0)
            features.append(1.0 if context.get('dynamic_content') else 0.0)

            return features

        except Exception as e:
            logger.debug(f"Error extracting pattern features: {e}")
            return None

    async def _extract_prediction_features(self, context: Dict[str, Any]) -> Dict[str, Any]:
        """Extract features for strategy prediction."""
        features = {}

        try:
            # URL/domain features
            urls = context.get('urls', [])
            if urls:
                from urllib.parse import urlparse
                domains = list(set(urlparse(url).netloc for url in urls if url))
                features['domain_count'] = len(domains)
                features['url_count'] = len(urls)

            # Site characteristics
            site_analysis = context.get('site_analysis', {})
            features['javascript_heavy'] = 1.0 if site_analysis.get('javascript_heavy') else 0.0
            features['dynamic_content'] = 1.0 if site_analysis.get('dynamic_content') else 0.0

            # Temporal features
            now = datetime.now(timezone.utc)
            features['hour'] = now.hour / 24.0
            features['day_of_week'] = now.weekday() / 7.0
            features['is_weekend'] = 1.0 if now.weekday() >= 5 else 0.0

            # Historical performance for this context
            domain = context.get('domain', '')
            if domain and hasattr(self, 'domain_performance'):
                perf = self.domain_performance.get(domain, {})
                features['historical_success_rate'] = perf.get('success_rate', 0.5)

        except Exception as e:
            logger.warning(f"Error extracting prediction features: {e}")

        return features

