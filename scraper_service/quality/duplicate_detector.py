"""
Duplicate Detector
Advanced duplicate detection using vector similarity and fuzzy matching.
Detects near-duplicate sailboat listings across different sources with high precision.
"""

import time
from typing import Dict, List, Optional, Any, Tuple
from enum import Enum
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone

from utils.data_utils import extract_numeric_value, text_similarity, extract_domain  # noqa: F401  (re-exports for callers)

try:
    PHONETICS_AVAILABLE = True
except ImportError:
    PHONETICS_AVAILABLE = False
    # Fallback phonetics implementation
    class phonetics:
        @staticmethod
        def soundex(text):
            """Simple Soundex implementation fallback"""
            if not text:
                return "0000"
            text = text.upper()
            # Keep first letter
            result = text[0]
            # Map consonants
            mapping = {'BFPV': '1', 'CGJKQSXZ': '2', 'DT': '3', 'L': '4', 'MN': '5', 'R': '6'}
            for char in text[1:]:
                for key, value in mapping.items():
                    if char in key:
                        if len(result) == 0 or result[-1] != value:
                            result += value
                        break
            # Pad with zeros and truncate to 4 chars
            result = (result + "0000")[:4]
            return result

import structlog

logger = structlog.get_logger(__name__)
from config import config

from .dedup import (
    StringSimilarityMixin,
    SimilarityMethodsMixin,
    CrossSourceMixin,
    PatternAnalysisMixin,
)


class SimilarityMethod(Enum):
    EXACT = "exact"
    FUZZY = "fuzzy"
    SEMANTIC = "semantic"
    COMPOSITE = "composite"


class DuplicateType(Enum):
    EXACT_DUPLICATE = "exact_duplicate"
    NEAR_DUPLICATE = "near_duplicate"
    POSSIBLE_DUPLICATE = "possible_duplicate"
    VARIANT = "variant"


@dataclass
class SimilarityScore:
    """Similarity score for a specific field or method"""
    method: SimilarityMethod
    field: Optional[str]
    score: float
    confidence: float
    metadata: Dict[str, Any] = field(default_factory=dict)


@dataclass
class DuplicateResult:
    """Result of duplicate detection between two records"""
    record1_id: str
    record2_id: str
    duplicate_type: DuplicateType
    overall_similarity: float
    confidence: float
    similarity_scores: List[SimilarityScore]
    matching_fields: List[str]
    differing_fields: List[str]
    evidence: Dict[str, Any]
    metadata: Dict[str, Any] = field(default_factory=dict)


@dataclass
class DeduplicationResult:
    """Result of deduplication process"""
    total_records: int
    unique_records: int
    duplicates_found: int
    duplicate_groups: List[List[str]]
    duplicate_details: List[DuplicateResult]
    processing_time_ms: float
    timestamp: datetime = field(default_factory=datetime.utcnow)


class DuplicateDetector(
    # NOTE: PatternAnalysisMixin is listed BEFORE CrossSourceMixin so its
    # `_calculate_boat_specific_similarity(records)` matrix overload wins
    # over the pair-wise version on `CrossSourceMixin`. This preserves the
    # historic behaviour of the single-file implementation, where the
    # second `def` of that name shadowed the first.
    PatternAnalysisMixin,
    CrossSourceMixin,
    SimilarityMethodsMixin,
    StringSimilarityMixin,
):
    """Advanced duplicate detection system using multiple similarity methods with cross-source detection"""

    def __init__(self, vector_service=None):
        self.vector_service = vector_service
        self.similarity_thresholds = self._initialize_thresholds()
        self.field_weights = self._initialize_field_weights()
        self.detection_history = []
        self.known_duplicates_cache = {}

        # Enhanced performance tracking
        self.performance_metrics = {
            'total_comparisons': 0,
            'duplicates_detected': 0,
            'avg_processing_time_ms': 0,
            'false_positives': 0,
            'false_negatives': 0,
            'method_usage': {method.value: 0 for method in SimilarityMethod},
            'cross_source_duplicates': 0,
            'same_source_duplicates': 0,
            'domain_duplicate_patterns': {},
            'model_specific_duplicates': {}
        }

        # Advanced configuration
        self.enable_phonetic_matching = config.get_bool('ENABLE_PHONETIC_MATCHING', True) and PHONETICS_AVAILABLE
        self.enable_cross_source_detection = config.get_bool('ENABLE_CROSS_SOURCE_DETECTION', True)
        self.enable_price_trend_analysis = config.get_bool('ENABLE_PRICE_TREND_ANALYSIS', True)
        self.max_cache_age_hours = config.get_int('DUPLICATE_CACHE_MAX_AGE_HOURS', 24)

        # Domain-specific patterns for boat listings
        self.boat_make_synonyms = self._initialize_boat_make_synonyms()
        self.common_model_variations = self._initialize_model_variations()
        self.price_anomaly_threshold = config.get_float('PRICE_ANOMALY_THRESHOLD', 0.5)  # 50% price difference

    def _initialize_thresholds(self) -> Dict[str, float]:
        """Initialize similarity thresholds for different duplicate types"""
        return {
            'exact_duplicate': 0.95,      # 95%+ similarity = exact duplicate
            'near_duplicate': 0.85,       # 85%+ similarity = near duplicate
            'possible_duplicate': 0.70,   # 70%+ similarity = possible duplicate
            'variant': 0.60,              # 60%+ similarity = variant/related
            'fuzzy_text_threshold': 0.85, # Fuzzy text matching threshold
            'price_tolerance': 0.10,      # 10% price tolerance
            'year_tolerance': 1,          # 1 year tolerance
            'dimension_tolerance': 0.05,  # 5% dimension tolerance
            'semantic_threshold': 0.75    # Semantic similarity threshold
        }

    def _initialize_field_weights(self) -> Dict[str, float]:
        """Initialize field importance weights for similarity calculation.

        HIN is the strongest identifier - if HIN matches, it's the same physical boat.
        Weights are adjusted to prioritize HIN and provide price tolerance.
        """
        return {
            # HIGHEST weight - definitive identifiers
            'hin': 0.25,  # Hull Identification Number - INSTANT match if exact

            # High-weight fields (strong duplicate indicators)
            'title': 0.18,
            'price': 0.15,  # Reduced to allow 10% tolerance matching
            'year': 0.12,
            'make': 0.10,
            'model': 0.10,
            'length': 0.10,

            # Medium-weight fields
            'location': 0.06,
            'beam': 0.04,
            'draft': 0.04,
            'description': 0.08,
            'length_overall': 0.08,  # Alternative length field

            # Lower-weight fields
            'engine': 0.03,
            'hull_material': 0.03,
            'fuel_type': 0.02,
            'features': 0.05,
            'images': 0.03,
            'contact': 0.02,
            'url': 0.01,  # URLs often differ for same boat

            # Cross-source detection fields
            'source_domain': 0.02,
            'external_id': 0.05,  # Renamed from listing_id for consistency
            'listing_id': 0.05,
            'registration_number': 0.10,

            # Metadata fields
            'listing_date': 0.01,
            'boat_type': 0.04,
            'condition': 0.03
        }

    def _initialize_boat_make_synonyms(self) -> Dict[str, List[str]]:
        """Initialize boat make synonyms for better matching"""
        return {
            'catalina': ['catalina yachts', 'catalina sailboats'],
            'hunter': ['hunter marine', 'hunter sailboats'],
            'beneteau': ['beneteau usa', 'beneteau sailboats'],
            'jeanneau': ['jeanneau usa', 'jeanneau sailboats'],
            'pearson': ['pearson yachts', 'pearson sailboats'],
            'islander': ['islander yachts', 'islander sailboats'],
            'cal': ['cal yachts', 'cal sailboats'],
            'csx': ['catalina'], # CSX is made by Catalina
            'morgan': ['morgan yachts', 'morgan sailboats'],
            'ericson': ['ericson yachts', 'ericson sailboats']
        }

    def _initialize_model_variations(self) -> Dict[str, List[str]]:
        """Initialize common model name variations"""
        return {
            # Common model number variations
            '30': ['30-2', '30/2', '30 mk2', '30 mkii'],
            '34': ['34-2', '34/2', '34 mk2', '34 mkii'],
            '36': ['36-2', '36/2', '36 mk2', '36 mkii'],
            # Wing keel variations
            'wing': ['wk', 'wing keel'],
            'standard': ['std', 'deep keel'],
            # Hull number variations
            'mk': ['mark', 'mk.', 'mk-'],
            'ii': ['2', 'two']
        }

    async def detect_duplicates(
        self,
        records: List[Dict[str, Any]],
        method: SimilarityMethod = SimilarityMethod.COMPOSITE,
        batch_size: int = 100
    ) -> DeduplicationResult:
        """Detect duplicates in a collection of records"""
        start_time = time.time()

        try:
            if len(records) < 2:
                return DeduplicationResult(
                    total_records=len(records),
                    unique_records=len(records),
                    duplicates_found=0,
                    duplicate_groups=[],
                    duplicate_details=[],
                    processing_time_ms=(time.time() - start_time) * 1000
                )

            logger.info(f"Starting duplicate detection for {len(records)} records using {method.value} method")

            # Add IDs to records if not present
            for i, record in enumerate(records):
                if 'id' not in record:
                    record['id'] = f"record_{i}"

            # Perform pairwise comparisons in batches
            duplicate_results = []
            total_comparisons = 0

            for i in range(0, len(records), batch_size):
                batch_end = min(i + batch_size, len(records))
                batch_records = records[i:batch_end]

                batch_results = await self._process_batch(batch_records, records, method)
                duplicate_results.extend(batch_results)

                # Count comparisons in this batch
                batch_size_actual = len(batch_records)
                remaining_records = len(records) - i
                batch_comparisons = batch_size_actual * remaining_records - (batch_size_actual * (batch_size_actual + 1)) // 2
                total_comparisons += batch_comparisons

                if i % (batch_size * 5) == 0:
                    logger.debug(f"Processed {i + batch_size_actual} records, found {len(duplicate_results)} potential duplicates")

            # Group duplicates
            duplicate_groups = self._group_duplicates(duplicate_results)

            # Calculate statistics
            unique_records = len(records) - sum(len(group) - 1 for group in duplicate_groups)
            duplicates_found = len(records) - unique_records

            processing_time = (time.time() - start_time) * 1000

            result = DeduplicationResult(
                total_records=len(records),
                unique_records=unique_records,
                duplicates_found=duplicates_found,
                duplicate_groups=duplicate_groups,
                duplicate_details=duplicate_results,
                processing_time_ms=processing_time
            )

            # Update metrics
            self.performance_metrics['total_comparisons'] += total_comparisons
            self.performance_metrics['duplicates_detected'] += duplicates_found
            self.performance_metrics['method_usage'][method.value] += 1

            avg_time = self.performance_metrics['avg_processing_time_ms']
            count = self.performance_metrics['method_usage'][method.value]
            new_avg = ((avg_time * (count - 1)) + processing_time) / count
            self.performance_metrics['avg_processing_time_ms'] = new_avg

            logger.info(f"Duplicate detection complete: {duplicates_found} duplicates found in {processing_time:.1f}ms")

            return result

        except Exception as e:
            logger.error(f"Duplicate detection failed: {e}")
            return DeduplicationResult(
                total_records=len(records) if records else 0,
                unique_records=0,
                duplicates_found=0,
                duplicate_groups=[],
                duplicate_details=[],
                processing_time_ms=(time.time() - start_time) * 1000
            )

    async def _process_batch(
        self,
        batch_records: List[Dict[str, Any]],
        all_records: List[Dict[str, Any]],
        method: SimilarityMethod
    ) -> List[DuplicateResult]:
        """Process a batch of records for duplicate detection"""
        batch_results = []

        for i, record1 in enumerate(batch_records):
            # Compare with remaining records in batch
            for j in range(i + 1, len(batch_records)):
                record2 = batch_records[j]
                result = await self._compare_records(record1, record2, method)
                if result:
                    batch_results.append(result)

            # Compare with all subsequent records not in batch
            batch_start_index = all_records.index(record1) + 1
            for k in range(batch_start_index, len(all_records)):
                if k < len(batch_records) + all_records.index(batch_records[0]):
                    continue  # Already compared within batch

                record2 = all_records[k]
                result = await self._compare_records(record1, record2, method)
                if result:
                    batch_results.append(result)

        return batch_results

    async def _compare_records(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any],
        method: SimilarityMethod
    ) -> Optional[DuplicateResult]:
        """Compare two records for similarity"""
        try:
            # Quick cache check
            cache_key = self._create_comparison_cache_key(record1, record2)
            if cache_key in self.known_duplicates_cache:
                cached_result = self.known_duplicates_cache[cache_key]
                if cached_result['timestamp'] > datetime.now(timezone.utc) - timedelta(hours=1):
                    return cached_result['result']

            similarity_scores = []

            if method == SimilarityMethod.EXACT:
                similarity_scores = await self._calculate_exact_similarity(record1, record2)
            elif method == SimilarityMethod.FUZZY:
                similarity_scores = await self._calculate_fuzzy_similarity(record1, record2)
            elif method == SimilarityMethod.SEMANTIC:
                similarity_scores = await self._calculate_semantic_similarity(record1, record2)
            else:  # COMPOSITE
                similarity_scores = await self._calculate_composite_similarity(record1, record2)

            if not similarity_scores:
                return None

            # Calculate overall similarity using weighted average
            overall_similarity = self._calculate_weighted_similarity(similarity_scores, record1, record2)

            # Determine duplicate type based on similarity
            duplicate_type = self._determine_duplicate_type(overall_similarity)

            # Only return results above minimum threshold
            if overall_similarity < self.similarity_thresholds['variant']:
                return None

            # Calculate confidence based on number of matching fields and score variance
            confidence = self._calculate_confidence(similarity_scores, overall_similarity)

            # Identify matching and differing fields
            matching_fields, differing_fields = self._analyze_field_differences(
                record1, record2, similarity_scores
            )

            # Gather evidence
            evidence = self._gather_evidence(record1, record2, similarity_scores)

            result = DuplicateResult(
                record1_id=record1.get('id', 'unknown'),
                record2_id=record2.get('id', 'unknown'),
                duplicate_type=duplicate_type,
                overall_similarity=overall_similarity,
                confidence=confidence,
                similarity_scores=similarity_scores,
                matching_fields=matching_fields,
                differing_fields=differing_fields,
                evidence=evidence,
                metadata={
                    'method': method.value,
                    'comparison_timestamp': datetime.now(timezone.utc).isoformat()
                }
            )

            # Cache result
            self.known_duplicates_cache[cache_key] = {
                'result': result,
                'timestamp': datetime.now(timezone.utc)
            }

            return result

        except Exception as e:
            logger.error(f"Record comparison failed: {e}")
            return None

    def _group_duplicates(self, duplicate_results: List[DuplicateResult]) -> List[List[str]]:
        """Group duplicate results into clusters"""
        # Create graph of connections
        connections = {}
        for result in duplicate_results:
            id1, id2 = result.record1_id, result.record2_id

            if id1 not in connections:
                connections[id1] = set()
            if id2 not in connections:
                connections[id2] = set()

            connections[id1].add(id2)
            connections[id2].add(id1)

        # Find connected components (duplicate groups)
        visited = set()
        groups = []

        for record_id in connections:
            if record_id not in visited:
                group = []
                stack = [record_id]

                while stack:
                    current = stack.pop()
                    if current not in visited:
                        visited.add(current)
                        group.append(current)

                        # Add connected records
                        for connected in connections[current]:
                            if connected not in visited:
                                stack.append(connected)

                if len(group) > 1:  # Only include actual groups
                    groups.append(group)

        return groups

    def get_duplicate_statistics(self) -> Dict[str, Any]:
        """Get duplicate detection statistics"""
        total_duplicates = (self.performance_metrics['cross_source_duplicates'] +
                           self.performance_metrics['same_source_duplicates'])

        return {
            'performance_metrics': self.performance_metrics,
            'detection_summary': {
                'total_duplicates_detected': total_duplicates,
                'cross_source_duplicates': self.performance_metrics['cross_source_duplicates'],
                'same_source_duplicates': self.performance_metrics['same_source_duplicates'],
                'cross_source_percentage': (
                    self.performance_metrics['cross_source_duplicates'] / total_duplicates * 100
                    if total_duplicates > 0 else 0
                )
            },
            'configuration': {
                'phonetic_matching_enabled': self.enable_phonetic_matching,
                'cross_source_detection_enabled': self.enable_cross_source_detection,
                'price_trend_analysis_enabled': self.enable_price_trend_analysis,
                'cache_max_age_hours': self.max_cache_age_hours
            },
            'detection_history_size': len(self.detection_history),
            'cache_size': len(self.known_duplicates_cache),
            'thresholds': self.similarity_thresholds,
            'field_weights': self.field_weights,
            'domain_patterns': self.performance_metrics['domain_duplicate_patterns'],
            'boat_make_synonyms_count': len(self.boat_make_synonyms),
            'model_variations_count': len(self.common_model_variations)
        }

    def update_thresholds(self, new_thresholds: Dict[str, float]):
        """Update similarity thresholds"""
        self.similarity_thresholds.update(new_thresholds)
        logger.info(f"Updated similarity thresholds: {new_thresholds}")

    async def analyze_duplicate_patterns(self) -> Dict[str, Any]:
        """Analyze patterns in detected duplicates for insights"""
        analysis = {
            'cross_source_patterns': self.performance_metrics['domain_duplicate_patterns'],
            'most_duplicated_domains': {},
            'common_duplicate_factors': {},
            'recommendations': []
        }

        # Analyze domain patterns
        if self.performance_metrics['domain_duplicate_patterns']:
            sorted_patterns = sorted(
                self.performance_metrics['domain_duplicate_patterns'].items(),
                key=lambda x: x[1],
                reverse=True
            )
            analysis['most_duplicated_domains'] = dict(sorted_patterns[:10])

        # Generate recommendations
        if self.performance_metrics['cross_source_duplicates'] > self.performance_metrics['same_source_duplicates']:
            analysis['recommendations'].append(
                'High cross-source duplication detected. Consider implementing real-time cross-source deduplication.'
            )

        total_comparisons = self.performance_metrics['total_comparisons']
        if total_comparisons > 0:
            false_positive_rate = self.performance_metrics['false_positives'] / total_comparisons
            if false_positive_rate > 0.05:  # 5% threshold
                analysis['recommendations'].append(
                    f'False positive rate ({false_positive_rate:.1%}) is high. Consider adjusting similarity thresholds.'
                )

        return analysis

    def clear_cache(self):
        """Clear duplicate detection cache with age-based cleanup"""
        if not self.known_duplicates_cache:
            return

        # Remove old cache entries
        cutoff_time = datetime.now(timezone.utc) - timedelta(hours=self.max_cache_age_hours)
        keys_to_remove = [
            key for key, value in self.known_duplicates_cache.items()
            if value.get('timestamp', datetime.min) < cutoff_time
        ]

        for key in keys_to_remove:
            del self.known_duplicates_cache[key]

        logger.info(f"Duplicate detection cache cleaned: removed {len(keys_to_remove)} old entries, {len(self.known_duplicates_cache)} remaining")

    async def deduplicate_batch(
        self,
        records: List[Dict[str, Any]],
        keep_best: bool = True
    ) -> Tuple[List[Dict[str, Any]], List[Dict[str, Any]]]:
        """
        Remove duplicates from a batch of records.

        Args:
        records: List of records to deduplicate
        keep_best: If True, keep the most complete record from each duplicate group

        Returns:
        Tuple of (unique_records, duplicate_records)
        """
        if len(records) < 2:
            return records, []

        logger.info(f"🔍 Starting batch deduplication for {len(records)} records")

        # Detect duplicates
        dedup_result = await self.detect_duplicates(records, SimilarityMethod.COMPOSITE)

        if dedup_result.duplicates_found == 0:
            logger.info(f"✅ No duplicates found in batch of {len(records)} records")
            return records, []

        logger.info(f"🔄 Found {dedup_result.duplicates_found} duplicates in {len(dedup_result.duplicate_groups)} groups")

        # Track which records to keep vs discard
        records_to_discard = set()

        for group in dedup_result.duplicate_groups:
            if len(group) < 2:
                continue

            if keep_best:
                # Score each record by completeness (more non-null fields = better)
                best_record_id = None
                best_score = -1

                for record_id in group:
                    # Find the record
                    record = next((r for r in records if r.get('id') == record_id), None)
                    if record:
                        # Calculate completeness score
                        score = self._calculate_completeness_score(record)
                        if score > best_score:
                            best_score = score
                            best_record_id = record_id

                # Mark all but the best for discard
                for record_id in group:
                    if record_id != best_record_id:
                        records_to_discard.add(record_id)
            else:
                # Keep only the first record
                for record_id in group[1:]:
                    records_to_discard.add(record_id)

        # Split records into unique and duplicate lists
        unique_records = []
        duplicate_records = []

        for record in records:
            record_id = record.get('id')
            if record_id in records_to_discard:
                duplicate_records.append(record)
            else:
                unique_records.append(record)

        logger.info(f"✅ Deduplication complete: {len(unique_records)} unique, {len(duplicate_records)} duplicates removed")

        return unique_records, duplicate_records

    def _calculate_completeness_score(self, record: Dict[str, Any]) -> float:
        """
        Calculate how complete/filled a record is.
        More important fields get higher weight.
        """
        weighted_fields = {
            'title': 2.0,
            'make': 3.0,
            'model': 3.0,
            'year': 2.5,
            'price': 2.5,
            'length': 1.5,
            'beam': 1.0,
            'draft': 1.0,
            'description': 2.0,
            'location': 1.5,
            'city': 1.0,
            'state': 1.0,
            'country': 1.0,
            'source_url': 1.5,
            'images': 2.0,
            'external_listing_id': 1.5,
        }

        total_weight = sum(weighted_fields.values())
        score = 0.0

        for field, weight in weighted_fields.items():
            value = record.get(field)
            if value:
                # Check if the value is meaningful (not just whitespace or empty list)
                if isinstance(value, str) and value.strip():
                    score += weight
                elif isinstance(value, list) and len(value) > 0:
                    score += weight
                elif isinstance(value, (int, float)) and value > 0:
                    score += weight
                elif value:  # Other truthy values
                    score += weight

        return score / total_weight if total_weight > 0 else 0.0



# Global instance
_duplicate_detector: Optional[DuplicateDetector] = None


def get_duplicate_detector() -> DuplicateDetector:
    """Get the global duplicate detector instance"""
    global _duplicate_detector
    if _duplicate_detector is None:
        _duplicate_detector = DuplicateDetector()
    return _duplicate_detector
