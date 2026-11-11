"""Adaptive learning + reputation/quality helpers for PatternLearningService."""

import hashlib
import time
from collections import defaultdict
from datetime import datetime, timezone
from typing import Dict, List, Any
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class AdaptiveLearningMixin:
    async def learn_from_extraction(
        self,
        url: str,
        content: str,
        instruction: str,
        extraction_result: Dict[str, Any],
        extraction_metadata: Dict[str, Any] = None
    ) -> bool:
        """
        learning method that orchestrates adaptive learning across all components.
        This is the core method for continuous improvement of the extraction system.
        """
        try:
            logger.info(f"Learning from extraction: {url}")

            # Initialize metadata if not provided
            extraction_metadata = extraction_metadata or {}

            # Extract key learning indicators
            extraction_quality = extraction_result.get('extraction_quality', 0.5)
            extraction_success = extraction_result.get('success', False)
            extracted_items = extraction_result.get('extracted_items', [])

            # Only learn from successful, high-quality extractions
            if not extraction_success or extraction_quality < 0.5:
                logger.debug(f"Skipping learning from low-quality extraction (quality: {extraction_quality})")
                return False

            # 1. Store extraction pattern for future reuse
            pattern_stored = await self.store_extraction_pattern(
                url, content, instruction, extraction_result, extraction_quality
            )

            if pattern_stored:
                logger.info(f"Stored extraction pattern with quality {extraction_quality:.2f}")

            # 2. Learn URL patterns for discovery optimization
            await self._learn_url_discovery_patterns(url, extracted_items, extraction_quality)

            # 3. Learn content structure patterns
            await self._learn_content_structure_patterns(content, extracted_items, extraction_quality)

            # 4. Learn domain-specific extraction strategies
            await self._learn_domain_strategies(url, extraction_result, extraction_metadata)

            # 5. Update quality prediction models
            await self._update_quality_prediction_models(url, content, extraction_quality)

            # 6. Learn semantic relationships for knowledge graph
            await self._learn_semantic_relationships(extracted_items, url)

            # 7. Update performance metrics
            self._update_learning_metrics(extraction_result, extraction_quality)

            logger.info(f"Adaptive learning completed for {url} with quality {extraction_quality:.2f}")
            return True

        except Exception as e:
            logger.error(f"Failed to learn from extraction for {url}: {e}")
            return False

    async def _learn_url_discovery_patterns(
        self,
        url: str,
        extracted_items: List[Dict[str, Any]],
        extraction_quality: float
    ):
        """Learn URL patterns that lead to successful extractions"""
        try:
            if not self.vector_service:
                return

            # Determine content type from extracted items
            content_type = self._classify_extracted_content_type(extracted_items)

            # Store successful URL pattern
            success_indicators = [
                f"content_type:{content_type}",
                f"quality:{extraction_quality:.2f}",
                f"items_extracted:{len(extracted_items)}"
            ]

            await self.vector_service.store_url_pattern(
                url, content_type, success_indicators
            )

            logger.debug(f"Learned URL pattern for {content_type} content with quality {extraction_quality:.2f}")

        except Exception as e:
            logger.debug(f"Failed to learn URL discovery patterns: {e}")

    async def _learn_content_structure_patterns(
        self,
        content: str,
        extracted_items: List[Dict[str, Any]],
        extraction_quality: float
    ):
        """Learn content structure patterns that indicate high-quality extraction opportunities"""
        try:
            # Analyze content structure
            content_structure = {
                'length': len(content),
                'word_count': len(content.split()),
                'line_count': len(content.split('\n')),
                'has_structured_data': self._detect_structured_data_indicators(content),
                'data_density': self._calculate_content_data_density(content),
                'extraction_markers': self._identify_extraction_markers(content)
            }

            # Store content structure pattern for high-quality extractions
            if extraction_quality > 0.7:
                # Create content pattern signature
                pattern_signature = self._create_content_pattern_signature(content_structure, extracted_items)

                # Store in local pattern cache
                cache_key = hashlib.md5(pattern_signature.encode()).hexdigest()
                self.pattern_cache[cache_key] = {
                    'pattern': content_structure,
                    'quality': extraction_quality,
                    'items_extracted': len(extracted_items),
                    'timestamp': time.time()
                }

                logger.debug(f"Learned content structure pattern with quality {extraction_quality:.2f}")

        except Exception as e:
            logger.debug(f"Failed to learn content structure patterns: {e}")

    async def _learn_domain_strategies(
        self,
        url: str,
        extraction_result: Dict[str, Any],
        extraction_metadata: Dict[str, Any]
    ):
        """Learn domain-specific extraction strategies"""
        try:
            domain = urlparse(url).netloc.lower()

            # Track successful strategies per domain
            if not hasattr(self, 'domain_strategies'):
                self.domain_strategies = {}

            if domain not in self.domain_strategies:
                self.domain_strategies[domain] = {
                    'successful_methods': defaultdict(list),
                    'quality_scores': [],
                    'extraction_patterns': [],
                    'best_strategy': None
                }

            # Record successful method
            extraction_method = extraction_metadata.get('extraction_method', 'llm')
            extraction_quality = extraction_result.get('extraction_quality', 0.5)

            self.domain_strategies[domain]['successful_methods'][extraction_method].append(extraction_quality)
            self.domain_strategies[domain]['quality_scores'].append(extraction_quality)

            # Update best strategy for domain
            method_averages = {}
            for method, scores in self.domain_strategies[domain]['successful_methods'].items():
                method_averages[method] = sum(scores) / len(scores)

            if method_averages:
                best_method = max(method_averages, key=method_averages.get)
                self.domain_strategies[domain]['best_strategy'] = {
                    'method': best_method,
                    'average_quality': method_averages[best_method],
                    'sample_size': len(self.domain_strategies[domain]['successful_methods'][best_method])
                }

            logger.debug(f"Updated domain strategy for {domain}: {extraction_method} with quality {extraction_quality:.2f}")

        except Exception as e:
            logger.debug(f"Failed to learn domain strategies: {e}")

    async def _update_quality_prediction_models(
        self,
        url: str,
        content: str,
        actual_quality: float
    ):
        """Update quality prediction models based on actual extraction results"""
        try:
            # Create feature vector for quality prediction
            features = {
                'content_length': len(content),
                'word_count': len(content.split()),
                'structured_data_indicators': len(self._detect_structured_data_indicators(content)),
                'data_density': self._calculate_content_data_density(content),
                'url_complexity': self._calculate_url_complexity_score(url),
                'domain_reputation': await self._get_domain_reputation_score(url)
            }

            # Store quality prediction training data
            if not hasattr(self, 'quality_training_data'):
                self.quality_training_data = []

            self.quality_training_data.append({
                'features': features,
                'actual_quality': actual_quality,
                'url': url,
                'timestamp': time.time()
            })

            # Limit training data size
            if len(self.quality_training_data) > 1000:
                self.quality_training_data = self.quality_training_data[-1000:]

            # Update prediction model (simple weighted average for now)
            if len(self.quality_training_data) >= 10:
                await self._retrain_quality_prediction_model()

            logger.debug(f"Updated quality prediction with actual quality {actual_quality:.2f}")

        except Exception as e:
            logger.debug(f"Failed to update quality prediction models: {e}")

    async def _learn_semantic_relationships(
        self,
        extracted_items: List[Dict[str, Any]],
        source_url: str
    ):
        """Learn semantic relationships between extracted items for knowledge graph building"""
        try:
            if not self.vector_service or not extracted_items:
                return

            # Extract semantic features from items
            for item in extracted_items:
                if isinstance(item, dict):
                    # Store boat listing with semantic embedding
                    if self._is_boat_listing(item):
                        await self.vector_service.store_listing_embedding(item, source_url)

                    # Store boat specification if available
                    elif self._is_boat_specification(item):
                        boat_id = self._generate_boat_id(item)
                        await self.vector_service.store_boat_spec_embedding(item, boat_id)

            logger.debug(f"Learned semantic relationships for {len(extracted_items)} items from {source_url}")

        except Exception as e:
            logger.debug(f"Failed to learn semantic relationships: {e}")

    def _update_learning_metrics(self, extraction_result: Dict[str, Any], extraction_quality: float):
        """Update learning performance metrics"""
        try:
            # Update existing metrics
            self.learning_metrics['patterns_stored'] += 1

            # Add new learning-specific metrics
            if not hasattr(self, 'learning_performance_metrics'):
                self.learning_performance_metrics = {
                    'total_learning_sessions': 0,
                    'average_extraction_quality': 0.0,
                    'quality_improvement_rate': 0.0,
                    'successful_adaptations': 0,
                    'domains_learned': set()
                }

            # Update learning performance metrics
            self.learning_performance_metrics['total_learning_sessions'] += 1

            # Update average quality (running average)
            total_sessions = self.learning_performance_metrics['total_learning_sessions']
            current_avg = self.learning_performance_metrics['average_extraction_quality']
            new_avg = ((current_avg * (total_sessions - 1)) + extraction_quality) / total_sessions
            self.learning_performance_metrics['average_extraction_quality'] = new_avg

            # Track successful adaptations (high quality)
            if extraction_quality > 0.7:
                self.learning_performance_metrics['successful_adaptations'] += 1

            logger.debug(f"Updated learning metrics: avg quality {new_avg:.2f}, sessions {total_sessions}")

        except Exception as e:
            logger.debug(f"Failed to update learning metrics: {e}")

    async def _get_domain_reputation_score(self, url: str) -> float:
        """Get reputation score for domain based on historical performance"""
        try:
            domain = urlparse(url).netloc.lower()

            # Check Redis for domain performance metrics
            from config.redis_client import create_async_redis
            from config import config

            redis_client = create_async_redis(config.get('REDIS_URL'), decode_responses=True)
            domain_key = f"domain_reputation:{domain}"

            # Get domain metrics from Redis
            domain_data = await redis_client.hgetall(domain_key)

            if domain_data:
                # Calculate reputation based on actual metrics
                success_rate = float(domain_data.get('success_rate', 0.0))
                total_extractions = int(domain_data.get('total_extractions', 0))
                avg_quality = float(domain_data.get('avg_quality', 0.0))
                last_success_timestamp = domain_data.get('last_success_timestamp')

                # Calculate days since last success
                days_since_success = 999
                if last_success_timestamp:
                    last_success = datetime.fromisoformat(last_success_timestamp)
                    days_since_success = (datetime.now(timezone.utc) - last_success).days

                # Weight factors for reputation calculation
                base_score = success_rate * 0.4  # 40% success rate
                quality_score = avg_quality * 0.3  # 30% quality
                volume_score = min(total_extractions / 100, 1.0) * 0.2  # 20% volume (capped at 100)
                recency_score = max(0, (30 - days_since_success) / 30) * 0.1  # 10% recency (last 30 days)

                calculated_score = base_score + quality_score + volume_score + recency_score

                # Ensure score is between 0 and 1
                reputation_score = max(0.0, min(1.0, calculated_score))

                await redis_client.close()
                logger.debug(f"Domain {domain} reputation: {reputation_score:.3f} (success: {success_rate:.2f}, quality: {avg_quality:.2f}, volume: {total_extractions})")
                return reputation_score

            await redis_client.close()

            # Fallback to heuristic scoring for new domains
            known_good_domains = {
                'yachtworld.com': 0.95,
                'boats.com': 0.92,
                'boattrader.com': 0.90,
                'sailboatlistings.com': 0.88,
                'yachts.com': 0.85,
                'boatshed.com': 0.83,
                'rightboat.com': 0.80,
                'sailingworld.com': 0.78
            }

            if domain in known_good_domains:
                return known_good_domains[domain]
            elif any(good_domain in domain for good_domain in known_good_domains.keys()):
                return 0.75  # Subdomain of known good site
            elif any(term in domain for term in ['boat', 'yacht', 'marine', 'sail']):
                return 0.65  # Maritime-related domain
            elif any(term in domain for term in ['for-sale', 'marketplace', 'classifieds']):
                return 0.60  # General marketplace
            else:
                # Calculate score based on TLD and domain features
                score = 0.3  # Base score for unknown domains

                # TLD scoring
                if domain.endswith('.com'):
                    score += 0.15
                elif domain.endswith('.net'):
                    score += 0.12
                elif domain.endswith('.org'):
                    score += 0.10
                elif domain.endswith('.io'):
                    score += 0.08
                else:
                    score += 0.05

                # Domain structure scoring
                domain_parts = domain.split('.')
                if len(domain_parts) == 2:  # Simple domain (e.g., example.com)
                    score += 0.05
                elif len(domain_parts) > 3:  # Subdomain structure
                    score -= 0.05

                # Domain length scoring (shorter is slightly better)
                domain_name = domain_parts[0] if domain_parts else domain
                if len(domain_name) < 10:
                    score += 0.03
                elif len(domain_name) > 25:
                    score -= 0.03

                return max(0.0, min(1.0, score))

        except Exception as e:
            logger.debug(f"Could not get reputation for domain: {e}")
            # Fallback: calculate basic heuristic score from domain features
            try:
                domain = urlparse(url).netloc.lower()

                # Simple scoring for error fallback
                score = 0.35  # Base neutral score

                # Check for common indicators
                if any(term in domain for term in ['boat', 'yacht', 'marine', 'sail']):
                    score += 0.15
                if domain.endswith('.com'):
                    score += 0.10
                elif domain.endswith(('.net', '.org')):
                    score += 0.08
                if len(domain.split('.')) == 2:  # Simple domain structure
                    score += 0.05

                return max(0.0, min(1.0, score))
            except (ValueError, AttributeError, TypeError) as e:
                logger.debug(f"Domain reputation fallback calculation failed: {e}")
                return 0.35  # Neutral-low score on complete failure

    async def _retrain_quality_prediction_model(self):
        """Retrain quality prediction model with new data"""
        try:
            if not hasattr(self, 'quality_training_data') or len(self.quality_training_data) < 10:
                return

            # Simple model: weighted average based on feature similarity
            # In production, this could be replaced with ML models

            # Calculate feature weights based on correlation with quality
            feature_correlations = {}
            for feature_name in self.quality_training_data[0]['features'].keys():
                correlations = []
                for data_point in self.quality_training_data:
                    feature_value = data_point['features'][feature_name]
                    quality = data_point['actual_quality']
                    correlations.append((feature_value, quality))

                # Simple correlation calculation
                if correlations:
                    avg_feature = sum(c[0] for c in correlations) / len(correlations)
                    avg_quality = sum(c[1] for c in correlations) / len(correlations)

                    numerator = sum((c[0] - avg_feature) * (c[1] - avg_quality) for c in correlations)
                    denominator = sum((c[0] - avg_feature) ** 2 for c in correlations)

                    if denominator > 0:
                        feature_correlations[feature_name] = abs(numerator / denominator)
                    else:
                        feature_correlations[feature_name] = 0.0

            # Store updated model weights
            if not hasattr(self, 'quality_prediction_model'):
                self.quality_prediction_model = {}

            self.quality_prediction_model['feature_weights'] = feature_correlations
            self.quality_prediction_model['training_samples'] = len(self.quality_training_data)
            self.quality_prediction_model['last_updated'] = time.time()

            logger.debug(f"Retrained quality prediction model with {len(self.quality_training_data)} samples")

        except Exception as e:
            logger.debug(f"Failed to retrain quality prediction model: {e}")

    def _is_boat_listing(self, item: Dict[str, Any]) -> bool:
        """Check if item is a boat listing"""
        boat_listing_fields = ['price', 'make', 'model', 'year', 'length']
        return isinstance(item, dict) and sum(1 for field in boat_listing_fields if field in item) >= 3

    def _is_boat_specification(self, item: Dict[str, Any]) -> bool:
        """Check if item is a boat specification"""
        spec_fields = ['length_overall', 'beam', 'draft', 'displacement']
        return isinstance(item, dict) and sum(1 for field in spec_fields if field in item) >= 2

    def _generate_boat_id(self, item: Dict[str, Any]) -> str:
        """Generate unique boat ID from specification data"""
        try:
            make = item.get('make', '')
            model = item.get('model', '')
            year = item.get('year', '')
            length = item.get('length_overall', item.get('length', ''))

            id_string = f"{make}_{model}_{year}_{length}".lower().replace(' ', '_')
            return hashlib.md5(id_string.encode()).hexdigest()[:12]

        except (KeyError, TypeError, AttributeError) as e:
            logger.debug(f"Boat ID generation fell back to hash of full item: {e}")
            return hashlib.md5(str(item).encode()).hexdigest()[:12]
