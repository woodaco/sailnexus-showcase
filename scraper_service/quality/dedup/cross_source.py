"""
Cross-source duplicate detection for `DuplicateDetector`.

Adds the cross-source pipeline (group-by-domain, pairwise comparison
between sources) plus the boat-domain-specific similarity primitives
(make synonyms, model variations, dimensions, year, cross-source price,
hull / registration IDs, phonetics, weighted similarity with bonuses,
and cross-source evidence gathering). Composed into `DuplicateDetector`
via multiple inheritance.
"""

import logging
import re
import time
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional
from urllib.parse import urlparse

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


class CrossSourceMixin:
    async def detect_cross_source_duplicates(
        self,
        records: List[Dict[str, Any]],
        prioritize_cross_source: bool = True
    ) -> "DeduplicationResult":
        """Detect duplicates with special focus on cross-source detection"""
        from ..duplicate_detector import DeduplicationResult, SimilarityMethod

        start_time = time.time()

        try:
            # Group records by source domain for targeted cross-source comparison
            source_groups = self._group_records_by_source(records)

            logger.info(f"Detecting cross-source duplicates across {len(source_groups)} sources")

            all_duplicate_results = []

            # First: Cross-source duplicate detection (higher priority)
            if prioritize_cross_source and len(source_groups) > 1:
                cross_source_results = await self._detect_cross_source_pairs(source_groups)
                all_duplicate_results.extend(cross_source_results)
                self.performance_metrics['cross_source_duplicates'] += len(cross_source_results)

            # Second: Same-source duplicate detection
            for source_domain, source_records in source_groups.items():
                if len(source_records) > 1:
                    same_source_results = await self.detect_duplicates(
                        source_records,
                        SimilarityMethod.COMPOSITE,
                        batch_size=50
                    )
                    all_duplicate_results.extend(same_source_results.duplicate_details)
                    self.performance_metrics['same_source_duplicates'] += same_source_results.duplicates_found

            # Group all duplicates
            duplicate_groups = self._group_duplicates(all_duplicate_results)

            # Calculate statistics
            unique_records = len(records) - sum(len(group) - 1 for group in duplicate_groups)
            duplicates_found = len(records) - unique_records

            processing_time = (time.time() - start_time) * 1000

            return DeduplicationResult(
                total_records=len(records),
                unique_records=unique_records,
                duplicates_found=duplicates_found,
                duplicate_groups=duplicate_groups,
                duplicate_details=all_duplicate_results,
                processing_time_ms=processing_time
            )

        except Exception as e:
            logger.error(f"Cross-source duplicate detection failed: {e}")
            return DeduplicationResult(
                total_records=len(records) if records else 0,
                unique_records=0,
                duplicates_found=0,
                duplicate_groups=[],
                duplicate_details=[],
                processing_time_ms=(time.time() - start_time) * 1000
            )

    def _group_records_by_source(self, records: List[Dict[str, Any]]) -> Dict[str, List[Dict[str, Any]]]:
        """Group records by source domain for targeted comparison"""
        source_groups = {}

        for record in records:
            # Extract source domain
            source_url = record.get('source_url') or record.get('url', '')
            if source_url:
                domain = urlparse(source_url).netloc.lower()
                # Clean domain
                domain = domain.replace('www.', '')
            else:
                domain = record.get('source_domain', 'unknown')

            if domain not in source_groups:
                source_groups[domain] = []
            source_groups[domain].append(record)

        return source_groups

    async def _detect_cross_source_pairs(self, source_groups: Dict[str, List[Dict[str, Any]]]) -> List["DuplicateResult"]:
        """Detect duplicates specifically between different sources"""
        cross_source_results = []
        source_domains = list(source_groups.keys())

        # Compare each source pair
        for i, domain1 in enumerate(source_domains):
            for j in range(i + 1, len(source_domains)):
                domain2 = source_domains[j]

                logger.debug(f"Comparing {domain1} vs {domain2}")

                # Compare all records between these two sources
                for record1 in source_groups[domain1]:
                    for record2 in source_groups[domain2]:
                        result = await self._compare_cross_source_records(record1, record2, domain1, domain2)
                        if result:
                            cross_source_results.append(result)

        return cross_source_results

    async def _compare_cross_source_records(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any],
        domain1: str,
        domain2: str
    ) -> Optional["DuplicateResult"]:
        """Compare records from different sources with cross-source specific logic"""
        from ..duplicate_detector import DuplicateResult

        try:
            # Use enhanced composite similarity for cross-source
            similarity_scores = await self._calculate_cross_source_similarity(record1, record2)

            if not similarity_scores:
                return None

            # Calculate overall similarity with cross-source adjustments
            overall_similarity = self._calculate_cross_source_weighted_similarity(similarity_scores, record1, record2)

            # Lower threshold for cross-source duplicates (they're more valuable to detect)
            cross_source_threshold = self.similarity_thresholds['possible_duplicate'] - 0.1

            if overall_similarity < cross_source_threshold:
                return None

            # Determine duplicate type
            duplicate_type = self._determine_duplicate_type(overall_similarity)

            # Higher confidence for cross-source matches (they're rarer but more valuable)
            confidence = self._calculate_confidence(similarity_scores, overall_similarity) * 1.1
            confidence = min(1.0, confidence)

            # Analyze field differences
            matching_fields, differing_fields = self._analyze_field_differences(
                record1, record2, similarity_scores
            )

            # Gather cross-source specific evidence
            evidence = self._gather_cross_source_evidence(record1, record2, similarity_scores, domain1, domain2)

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
                    'method': 'cross_source_composite',
                    'source1_domain': domain1,
                    'source2_domain': domain2,
                    'comparison_timestamp': datetime.now(timezone.utc).isoformat()
                }
            )

            # Track domain-specific patterns
            domain_pair = f"{min(domain1, domain2)}::{max(domain1, domain2)}"
            if domain_pair not in self.performance_metrics['domain_duplicate_patterns']:
                self.performance_metrics['domain_duplicate_patterns'][domain_pair] = 0
            self.performance_metrics['domain_duplicate_patterns'][domain_pair] += 1

            return result

        except Exception as e:
            logger.error(f"Cross-source record comparison failed: {e}")
            return None

    async def _calculate_cross_source_similarity(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> List["SimilarityScore"]:
        """Calculate similarity with cross-source specific enhancements"""
        all_scores = []

        # 1. Standard composite similarity
        standard_scores = await self._calculate_composite_similarity(record1, record2)
        all_scores.extend(standard_scores)

        # 2. Enhanced boat-specific similarity
        boat_specific_scores = await self._calculate_boat_specific_similarity(record1, record2)
        all_scores.extend(boat_specific_scores)

        # 3. Cross-source price analysis
        price_similarity = self._calculate_cross_source_price_similarity(record1, record2)
        if price_similarity:
            all_scores.append(price_similarity)

        # 4. Hull ID and registration number matching
        id_similarities = self._calculate_boat_id_similarities(record1, record2)
        all_scores.extend(id_similarities)

        # 5. Phonetic name matching (for make/model variations)
        if self.enable_phonetic_matching:
            phonetic_scores = self._calculate_phonetic_similarities(record1, record2)
            all_scores.extend(phonetic_scores)

        return all_scores

    async def _calculate_boat_specific_similarity(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> List["SimilarityScore"]:
        """Calculate boat-specific similarity scores"""
        scores = []

        # Make/model with synonym handling
        make_score = self._calculate_make_similarity_with_synonyms(record1, record2)
        if make_score:
            scores.append(make_score)

        model_score = self._calculate_model_similarity_with_variations(record1, record2)
        if model_score:
            scores.append(model_score)

        # Dimensional similarity (more sophisticated than simple numeric)
        length_score = self._calculate_dimensional_similarity(record1, record2, 'length')
        if length_score:
            scores.append(length_score)

        beam_score = self._calculate_dimensional_similarity(record1, record2, 'beam')
        if beam_score:
            scores.append(beam_score)

        # Year similarity with tolerance for different listing years
        year_score = self._calculate_boat_year_similarity(record1, record2)
        if year_score:
            scores.append(year_score)

        return scores

    def _calculate_make_similarity_with_synonyms(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> Optional["SimilarityScore"]:
        """Calculate make similarity considering synonyms"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        make1 = record1.get('make', '').lower().strip()
        make2 = record2.get('make', '').lower().strip()

        if not make1 or not make2:
            return None

        # Direct match
        if make1 == make2:
            return SimilarityScore(
                method=SimilarityMethod.EXACT,
                field='make',
                score=1.0,
                confidence=1.0,
                metadata={'match_type': 'exact'}
            )

        # Check synonyms
        for canonical_make, synonyms in self.boat_make_synonyms.items():
            make1_matches = make1 == canonical_make or any(syn in make1 for syn in synonyms)
            make2_matches = make2 == canonical_make or any(syn in make2 for syn in synonyms)

            if make1_matches and make2_matches:
                return SimilarityScore(
                    method=SimilarityMethod.FUZZY,
                    field='make',
                    score=0.9,
                    confidence=0.85,
                    metadata={'match_type': 'synonym', 'canonical_make': canonical_make}
                )

        # Fuzzy string matching for typos/variations
        fuzzy_score = self._word_similarity(make1, make2)
        if fuzzy_score >= 0.7:
            return SimilarityScore(
                method=SimilarityMethod.FUZZY,
                field='make',
                score=fuzzy_score,
                confidence=0.7,
                metadata={'match_type': 'fuzzy'}
            )

        return None

    def _calculate_model_similarity_with_variations(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> Optional["SimilarityScore"]:
        """Calculate model similarity considering common variations"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        model1 = record1.get('model', '').lower().strip()
        model2 = record2.get('model', '').lower().strip()

        if not model1 or not model2:
            return None

        # Direct match
        if model1 == model2:
            return SimilarityScore(
                method=SimilarityMethod.EXACT,
                field='model',
                score=1.0,
                confidence=1.0,
                metadata={'match_type': 'exact'}
            )

        # Normalize common variations
        normalized1 = self._normalize_model_name(model1)
        normalized2 = self._normalize_model_name(model2)

        if normalized1 == normalized2:
            return SimilarityScore(
                method=SimilarityMethod.FUZZY,
                field='model',
                score=0.95,
                confidence=0.9,
                metadata={'match_type': 'normalized', 'normalized1': normalized1, 'normalized2': normalized2}
            )

        # Fuzzy matching for remaining differences
        fuzzy_score = self._word_similarity(normalized1, normalized2)
        if fuzzy_score >= 0.8:
            return SimilarityScore(
                method=SimilarityMethod.FUZZY,
                field='model',
                score=fuzzy_score,
                confidence=0.75,
                metadata={'match_type': 'fuzzy_normalized'}
            )

        return None

    def _normalize_model_name(self, model: str) -> str:
        """Normalize model name for better matching"""
        normalized = model.lower()

        # Apply common variations
        for pattern, replacements in self.common_model_variations.items():
            for replacement in replacements:
                normalized = normalized.replace(replacement, pattern)

        # Remove common noise words
        noise_words = ['sailboat', 'yacht', 'sloop', 'ketch', 'cutter']
        for noise in noise_words:
            normalized = normalized.replace(noise, '')

        # Clean up spacing
        normalized = re.sub(r'\s+', ' ', normalized).strip()

        return normalized

    def _calculate_dimensional_similarity(self, record1: Dict[str, Any], record2: Dict[str, Any], dimension: str) -> Optional["SimilarityScore"]:
        """Calculate dimensional similarity with boat-specific logic"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        # Try multiple field names for the same dimension
        field_alternatives = {
            'length': ['length', 'length_overall', 'loa', 'length_on_deck'],
            'beam': ['beam', 'width', 'beam_max'],
            'draft': ['draft', 'draft_max', 'draft_min']
        }

        val1 = None
        val2 = None

        # Find values using alternative field names
        for field_name in field_alternatives.get(dimension, [dimension]):
            if val1 is None:
                val1 = record1.get(field_name)
            if val2 is None:
                val2 = record2.get(field_name)

        if val1 is None or val2 is None:
            return None

        try:
            # Convert to float and handle various formats
            if isinstance(val1, str):
                val1 = float(re.search(r'([0-9]+\.?[0-9]*)', val1).group(1))
            if isinstance(val2, str):
                val2 = float(re.search(r'([0-9]+\.?[0-9]*)', val2).group(1))

            val1 = float(val1)
            val2 = float(val2)

            # Calculate percentage difference
            max_val = max(val1, val2)
            diff_percent = abs(val1 - val2) / max_val if max_val > 0 else 0

            # Boat-specific tolerances
            tolerance = {
                'length': 0.05,  # 5% tolerance for length
                'beam': 0.08,    # 8% tolerance for beam
                'draft': 0.15    # 15% tolerance for draft (more variable)
            }.get(dimension, 0.05)

            if diff_percent <= tolerance:
                score = 1.0 - (diff_percent / tolerance) * 0.3  # Scale from 1.0 to 0.7
                confidence = 0.9 if diff_percent <= tolerance / 2 else 0.7

                return SimilarityScore(
                    method=SimilarityMethod.EXACT,
                    field=dimension,
                    score=score,
                    confidence=confidence,
                    metadata={'val1': val1, 'val2': val2, 'diff_percent': diff_percent}
                )

        except (ValueError, TypeError, AttributeError):
            pass

        return None

    def _calculate_boat_year_similarity(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> Optional["SimilarityScore"]:
        """Calculate year similarity with boat-specific considerations"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        year1 = record1.get('year')
        year2 = record2.get('year')

        if not year1 or not year2:
            return None

        try:
            year1 = int(year1)
            year2 = int(year2)

            year_diff = abs(year1 - year2)

            # Exact match
            if year_diff == 0:
                return SimilarityScore(
                    method=SimilarityMethod.EXACT,
                    field='year',
                    score=1.0,
                    confidence=1.0,
                    metadata={'year_diff': 0}
                )

            # Same boat model might have slight year variations in different listings
            elif year_diff <= 2:
                score = 1.0 - (year_diff * 0.1)  # -10% per year difference
                return SimilarityScore(
                    method=SimilarityMethod.FUZZY,
                    field='year',
                    score=score,
                    confidence=0.8,
                    metadata={'year_diff': year_diff}
                )

        except (ValueError, TypeError):
            pass

        return None

    def _calculate_cross_source_price_similarity(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> Optional["SimilarityScore"]:
        """Calculate price similarity with cross-source considerations"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        price1 = record1.get('price')
        price2 = record2.get('price')

        if not price1 or not price2:
            return None

        try:
            # Clean price values
            if isinstance(price1, str):
                price1 = float(re.sub(r'[^0-9.]', '', price1))
            if isinstance(price2, str):
                price2 = float(re.sub(r'[^0-9.]', '', price2))

            price1 = float(price1)
            price2 = float(price2)

            if price1 <= 0 or price2 <= 0:
                return None

            # Calculate percentage difference
            max_price = max(price1, price2)
            diff_percent = abs(price1 - price2) / max_price

            # Cross-source price tolerance (higher than same-source)
            cross_source_tolerance = 0.15  # 15% tolerance for cross-source

            if diff_percent <= cross_source_tolerance:
                score = 1.0 - (diff_percent / cross_source_tolerance) * 0.4
                confidence = 0.7  # Lower confidence for cross-source price matching

                return SimilarityScore(
                    method=SimilarityMethod.FUZZY,
                    field='price',
                    score=score,
                    confidence=confidence,
                    metadata={
                        'price1': price1,
                        'price2': price2,
                        'diff_percent': diff_percent,
                        'cross_source': True
                    }
                )

        except (ValueError, TypeError):
            pass

        return None

    def _calculate_boat_id_similarities(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> List["SimilarityScore"]:
        """Calculate similarities for boat identification numbers"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        scores = []

        # Hull Identification Number (HIN)
        hin1 = record1.get('hin') or record1.get('hull_id') or record1.get('hull_number')
        hin2 = record2.get('hin') or record2.get('hull_id') or record2.get('hull_number')

        if hin1 and hin2:
            hin1_clean = re.sub(r'[^A-Z0-9]', '', str(hin1).upper())
            hin2_clean = re.sub(r'[^A-Z0-9]', '', str(hin2).upper())

            if hin1_clean == hin2_clean and len(hin1_clean) >= 12:  # Valid HIN length
                scores.append(SimilarityScore(
                    method=SimilarityMethod.EXACT,
                    field='hin',
                    score=1.0,
                    confidence=1.0,
                    metadata={'hin_match': True, 'hin': hin1_clean}
                ))

        # Registration number
        reg1 = record1.get('registration_number') or record1.get('reg_number')
        reg2 = record2.get('registration_number') or record2.get('reg_number')

        if reg1 and reg2:
            reg1_clean = re.sub(r'[^A-Z0-9]', '', str(reg1).upper())
            reg2_clean = re.sub(r'[^A-Z0-9]', '', str(reg2).upper())

            if reg1_clean == reg2_clean and len(reg1_clean) >= 4:
                scores.append(SimilarityScore(
                    method=SimilarityMethod.EXACT,
                    field='registration_number',
                    score=0.95,
                    confidence=0.9,
                    metadata={'reg_match': True, 'reg_number': reg1_clean}
                ))

        return scores

    def _calculate_phonetic_similarities(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> List["SimilarityScore"]:
        """Calculate phonetic similarities for make/model names"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore, phonetics

        scores = []

        try:
            # Phonetic matching for make
            make1 = record1.get('make', '')
            make2 = record2.get('make', '')

            if make1 and make2:
                # Use Soundex algorithm for phonetic matching
                soundex1 = phonetics.soundex(make1)
                soundex2 = phonetics.soundex(make2)

                if soundex1 == soundex2 and make1.lower() != make2.lower():
                    scores.append(SimilarityScore(
                        method=SimilarityMethod.FUZZY,
                        field='make',
                        score=0.8,
                        confidence=0.6,
                        metadata={'phonetic_match': True, 'soundex': soundex1}
                    ))

            # Phonetic matching for model
            model1 = record1.get('model', '')
            model2 = record2.get('model', '')

            if model1 and model2:
                soundex1 = phonetics.soundex(model1)
                soundex2 = phonetics.soundex(model2)

                if soundex1 == soundex2 and model1.lower() != model2.lower():
                    scores.append(SimilarityScore(
                        method=SimilarityMethod.FUZZY,
                        field='model',
                        score=0.75,
                        confidence=0.6,
                        metadata={'phonetic_match': True, 'soundex': soundex1}
                    ))

        except Exception as e:
            logger.debug(f"Phonetic matching failed: {e}")

        return scores

    def _calculate_cross_source_weighted_similarity(
        self,
        similarity_scores: List["SimilarityScore"],
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> float:
        """Calculate weighted similarity with cross-source adjustments"""
        if not similarity_scores:
            return 0.0

        # Base weighted calculation
        base_similarity = self._calculate_weighted_similarity(similarity_scores, record1, record2)

        # Cross-source specific bonuses
        bonus_factors = []

        # Strong ID matches get significant bonus
        for score in similarity_scores:
            if score.field in ['hin', 'registration_number'] and score.score >= 0.95:
                bonus_factors.append(0.2)  # 20% bonus for strong ID match
            elif score.field in ['make', 'model'] and score.score >= 0.9:
                bonus_factors.append(0.1)  # 10% bonus for strong make/model match

        # Apply bonuses
        total_bonus = sum(bonus_factors)
        adjusted_similarity = min(1.0, base_similarity + total_bonus)

        return adjusted_similarity

    def _gather_cross_source_evidence(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any],
        similarity_scores: List["SimilarityScore"],
        domain1: str,
        domain2: str
    ) -> Dict[str, Any]:
        """Gather evidence specific to cross-source duplicate detection"""
        evidence = self._gather_evidence(record1, record2, similarity_scores)

        # Add cross-source specific evidence
        evidence['cross_source_factors'] = {
            'source1_domain': domain1,
            'source2_domain': domain2,
            'price_difference': self._calculate_price_difference_percent(record1, record2),
            'listing_date_difference': self._calculate_date_difference_days(record1, record2),
            'unique_identifiers_match': any(
                score.field in ['hin', 'registration_number'] and score.score >= 0.95
                for score in similarity_scores
            )
        }

        # Flag potential price anomalies
        price_diff = evidence['cross_source_factors']['price_difference']
        if price_diff and price_diff > self.price_anomaly_threshold:
            evidence['warnings'] = evidence.get('warnings', [])
            evidence['warnings'].append(f'Large price difference: {price_diff:.1%}')

        return evidence

    def _calculate_price_difference_percent(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> Optional[float]:
        """Calculate percentage price difference"""
        price1 = record1.get('price')
        price2 = record2.get('price')

        if not price1 or not price2:
            return None

        try:
            if isinstance(price1, str):
                price1 = float(re.sub(r'[^0-9.]', '', price1))
            if isinstance(price2, str):
                price2 = float(re.sub(r'[^0-9.]', '', price2))

            price1 = float(price1)
            price2 = float(price2)

            if price1 <= 0 or price2 <= 0:
                return None

            max_price = max(price1, price2)
            return abs(price1 - price2) / max_price

        except (ValueError, TypeError):
            return None

    def _calculate_date_difference_days(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> Optional[int]:
        """Calculate difference in listing dates"""
        date1 = record1.get('listing_date')
        date2 = record2.get('listing_date')

        if not date1 or not date2:
            return None

        try:
            if isinstance(date1, str):
                date1 = datetime.fromisoformat(date1.replace('Z', '+00:00'))
            if isinstance(date2, str):
                date2 = datetime.fromisoformat(date2.replace('Z', '+00:00'))

            return abs((date1 - date2).days)

        except (ValueError, TypeError):
            return None
