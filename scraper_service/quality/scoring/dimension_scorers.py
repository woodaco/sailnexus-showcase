"""Per-dimension quality scorers and validity helpers

Auto-extracted from extraction_quality_scorer.py during the P5
large-file split. Behavior is unchanged; this module is a mixin
consumed by ExtractionQualityScorer so the orchestrator stays under
1500 LOC.
"""

from __future__ import annotations

import re
import statistics
from datetime import datetime, timezone
from typing import Any, Dict, Optional

import structlog

logger = structlog.get_logger(__name__)
from utils.data_utils import extract_numeric_value, text_similarity

from .._scorer_types import (
    QualityDimension,
    QualityMetric,
    QualityScore,
)


class DimensionScorersMixin:
    """Completeness/accuracy/consistency/richness/freshness/trustworthiness scoring plus the field-validity utilities they share."""

    
    async def _score_completeness(self, data: Dict[str, Any]) -> QualityScore:
        """Score data completeness"""
        try:
            metrics = {}
            issues = []
            suggestions = []
            
            # Field coverage metric
            critical_fields = self.quality_benchmarks['minimum_fields']['critical']
            important_fields = self.quality_benchmarks['minimum_fields']['important']
            nice_to_have_fields = self.quality_benchmarks['minimum_fields']['nice_to_have']
            
            critical_present = sum(1 for field in critical_fields if self._field_has_value(data, field))
            important_present = sum(1 for field in important_fields if self._field_has_value(data, field))
            nice_present = sum(1 for field in nice_to_have_fields if self._field_has_value(data, field))
            
            # Calculate coverage scores
            critical_coverage = (critical_present / len(critical_fields)) * 100
            important_coverage = (important_present / len(important_fields)) * 100
            nice_coverage = (nice_present / len(nice_to_have_fields)) * 100
            
            metrics[QualityMetric.FIELD_COVERAGE] = (
                critical_coverage * 0.6 + 
                important_coverage * 0.3 + 
                nice_coverage * 0.1
            )
            
            # Field quality metric - check quality of present fields
            field_quality_scores = []
            for field, value in data.items():
                if self._field_has_value(data, field):
                    quality = self._assess_field_quality(field, value)
                    field_quality_scores.append(quality)
            
            metrics[QualityMetric.FIELD_QUALITY] = statistics.mean(field_quality_scores) if field_quality_scores else 0
            
            # Identify issues and suggestions
            missing_critical = [f for f in critical_fields if not self._field_has_value(data, f)]
            if missing_critical:
                issues.append(f"Missing critical fields: {', '.join(missing_critical)}")
                suggestions.append("Add missing critical fields to improve completeness")
            
            missing_important = [f for f in important_fields if not self._field_has_value(data, f)]
            if missing_important:
                suggestions.append(f"Consider adding important fields: {', '.join(missing_important)}")
            
            # Overall completeness score
            overall_score = (metrics[QualityMetric.FIELD_COVERAGE] + metrics[QualityMetric.FIELD_QUALITY]) / 2
            
            # Confidence based on data availability
            confidence = min(95, 50 + (len(data) * 3))  # More fields = higher confidence
            
            return QualityScore(
                dimension=QualityDimension.COMPLETENESS,
                score=overall_score,
                confidence=confidence,
                contributing_metrics=metrics,
                issues=issues,
                suggestions=suggestions
            )
            
        except Exception as e:
            logger.error(f"Completeness scoring failed: {e}")
            return QualityScore(
                dimension=QualityDimension.COMPLETENESS,
                score=0,
                confidence=0,
                contributing_metrics={},
                issues=[f"Completeness scoring error: {str(e)}"],
                suggestions=[]
            )
    

    
    async def _score_accuracy(self, data: Dict[str, Any]) -> QualityScore:
        """Score data accuracy"""
        try:
            metrics = {}
            issues = []
            suggestions = []

            accuracy_scores = []

            # Validate each field against expected formats/ranges
            for field, value in data.items():
                if self._field_has_value(data, field) and field in self.quality_benchmarks['field_quality_thresholds']:
                    field_accuracy = self._validate_field_accuracy(field, value)
                    accuracy_scores.append(field_accuracy)

                    if field_accuracy < 70:
                        issues.append(f"Accuracy issue in field '{field}': {value}")
                        suggestions.append(f"Verify and correct {field} value")

            # Check for hallucinated/generic values - CRITICAL for preventing fake data
            hallucination_penalty = self._detect_generic_hallucinated_values(data)
            if hallucination_penalty > 0:
                accuracy_scores.append(max(0, 100 - hallucination_penalty))
                if hallucination_penalty >= 50:
                    issues.append("CRITICAL: Detected hallucinated/generic values in make or model fields")
                    suggestions.append("Extract REAL manufacturer and model names from the HTML, not generic placeholders")

            # Data coherence - internal consistency checks
            coherence_score = self._check_data_coherence(data)
            accuracy_scores.append(coherence_score)

            metrics[QualityMetric.DATA_COHERENCE] = coherence_score

            # Overall accuracy
            overall_accuracy = statistics.mean(accuracy_scores) if accuracy_scores else 50

            # Confidence based on number of validated fields
            confidence = min(95, 30 + len(accuracy_scores) * 8)

            return QualityScore(
                dimension=QualityDimension.ACCURACY,
                score=overall_accuracy,
                confidence=confidence,
                contributing_metrics=metrics,
                issues=issues,
                suggestions=suggestions
            )
            
        except Exception as e:
            logger.error(f"Accuracy scoring failed: {e}")
            return QualityScore(
                dimension=QualityDimension.ACCURACY,
                score=0,
                confidence=0,
                contributing_metrics={},
                issues=[f"Accuracy scoring error: {str(e)}"],
                suggestions=[]
            )
    

    
    async def _score_consistency(self, data: Dict[str, Any]) -> QualityScore:
        """Score data consistency"""
        try:
            metrics = {}
            issues = []
            suggestions = []
            
            consistency_checks = []
            
            # Cross-field consistency checks
            consistency_checks.append(self._check_price_consistency(data))
            consistency_checks.append(self._check_dimension_consistency(data))
            consistency_checks.append(self._check_temporal_consistency(data))
            consistency_checks.append(self._check_location_consistency(data))
            
            # Content uniqueness - check for repeated content
            uniqueness_score = self._check_content_uniqueness(data)
            consistency_checks.append(uniqueness_score)
            metrics[QualityMetric.CONTENT_UNIQUENESS] = uniqueness_score
            
            # Overall consistency
            overall_consistency = statistics.mean([score for score in consistency_checks if score is not None])
            
            # Generate issues based on failed checks
            if overall_consistency < 70:
                issues.append("Data consistency issues detected")
                suggestions.append("Review and validate data relationships")
            
            confidence = min(90, 40 + len([s for s in consistency_checks if s is not None]) * 10)
            
            return QualityScore(
                dimension=QualityDimension.CONSISTENCY,
                score=overall_consistency,
                confidence=confidence,
                contributing_metrics=metrics,
                issues=issues,
                suggestions=suggestions
            )
            
        except Exception as e:
            logger.error(f"Consistency scoring failed: {e}")
            return QualityScore(
                dimension=QualityDimension.CONSISTENCY,
                score=0,
                confidence=0,
                contributing_metrics={},
                issues=[f"Consistency scoring error: {str(e)}"],
                suggestions=[]
            )
    

    
    async def _score_richness(self, data: Dict[str, Any]) -> QualityScore:
        """Score data richness and information density"""
        try:
            metrics = {}
            issues = []
            suggestions = []
            
            # Information density - amount of useful information
            density_score = self._calculate_information_density(data)
            metrics[QualityMetric.INFORMATION_DENSITY] = density_score
            
            # Content richness indicators
            richness_indicators = 0
            total_indicators = 0
            
            # Check for rich description
            description = str(data.get('description', ''))
            if len(description) > 100:
                richness_indicators += 1
            total_indicators += 1
            
            # Check for images
            images = data.get('images', [])
            if isinstance(images, list) and len(images) > 0:
                richness_indicators += 1
            total_indicators += 1
            
            # Check for features list
            features = data.get('features', [])
            if isinstance(features, list) and len(features) > 3:
                richness_indicators += 1
            total_indicators += 1
            
            # Check for contact information
            contact = data.get('contact', {})
            if isinstance(contact, dict) and len(contact) > 0:
                richness_indicators += 1
            total_indicators += 1
            
            # Check for detailed specifications
            specs = ['beam', 'draft', 'displacement', 'engine', 'fuel_type']
            present_specs = sum(1 for spec in specs if self._field_has_value(data, spec))
            if present_specs >= 3:
                richness_indicators += 1
            total_indicators += 1
            
            richness_percentage = (richness_indicators / total_indicators) * 100
            
            # Overall richness score
            overall_richness = (density_score + richness_percentage) / 2
            
            if overall_richness < 60:
                suggestions.append("Add more detailed descriptions and specifications")
            if not images:
                suggestions.append("Include images to increase data richness")
            
            confidence = min(85, 50 + richness_indicators * 7)
            
            return QualityScore(
                dimension=QualityDimension.RICHNESS,
                score=overall_richness,
                confidence=confidence,
                contributing_metrics=metrics,
                issues=issues,
                suggestions=suggestions
            )
            
        except Exception as e:
            logger.error(f"Richness scoring failed: {e}")
            return QualityScore(
                dimension=QualityDimension.RICHNESS,
                score=0,
                confidence=0,
                contributing_metrics={},
                issues=[f"Richness scoring error: {str(e)}"],
                suggestions=[]
            )
    

    
    async def _score_freshness(self, data: Dict[str, Any], metadata: Optional[Dict[str, Any]]) -> QualityScore:
        """Score data freshness/temporal relevance"""
        try:
            metrics = {}
            issues = []
            suggestions = []
            
            # Check listing date
            listing_date = data.get('listing_date')
            extraction_date = metadata.get('extraction_timestamp') if metadata else datetime.now(timezone.utc)
            
            if isinstance(extraction_date, str):
                extraction_date = datetime.fromisoformat(extraction_date.replace('Z', '+00:00'))
            
            freshness_score = 100  # Default to maximum freshness
            
            if listing_date:
                try:
                    if isinstance(listing_date, str):
                        # Try to parse various date formats
                        listing_dt = self._parse_date(listing_date)
                    else:
                        listing_dt = listing_date
                    
                    if listing_dt:
                        age_days = (extraction_date - listing_dt).days
                        
                        if age_days <= 7:
                            freshness_score = 100
                        elif age_days <= 30:
                            freshness_score = 85
                        elif age_days <= 90:
                            freshness_score = 70
                        elif age_days <= 180:
                            freshness_score = 50
                        else:
                            freshness_score = 25
                            issues.append(f"Listing is {age_days} days old")
                            suggestions.append("Verify listing is still active")
                
                except Exception as e:
                    logger.debug(f"Failed to parse listing date: {e}")
                    freshness_score = 75  # Moderate score if date parsing fails
            
            else:
                freshness_score = 60  # Lower score if no listing date
                suggestions.append("Include listing date for better freshness assessment")
            
            metrics[QualityMetric.TEMPORAL_RELEVANCE] = freshness_score
            
            confidence = 80 if listing_date else 40
            
            return QualityScore(
                dimension=QualityDimension.FRESHNESS,
                score=freshness_score,
                confidence=confidence,
                contributing_metrics=metrics,
                issues=issues,
                suggestions=suggestions
            )
            
        except Exception as e:
            logger.error(f"Freshness scoring failed: {e}")
            return QualityScore(
                dimension=QualityDimension.FRESHNESS,
                score=50,  # Neutral score on error
                confidence=0,
                contributing_metrics={},
                issues=[f"Freshness scoring error: {str(e)}"],
                suggestions=[]
            )
    

    
    async def _score_trustworthiness(self, data: Dict[str, Any], metadata: Optional[Dict[str, Any]]) -> QualityScore:
        """Score data trustworthiness and source reliability"""
        try:
            metrics = {}
            issues = []
            suggestions = []
            
            trustworthiness_indicators = []
            
            # Source URL reliability
            url = data.get('url', '')
            if url:
                url_trust = self._assess_url_trustworthiness(url)
                trustworthiness_indicators.append(url_trust)
                
                if url_trust < 60:
                    issues.append("Source URL may not be reliable")
            
            # Contact information completeness
            contact = data.get('contact', {})
            if isinstance(contact, dict) and len(contact) > 0:
                trustworthiness_indicators.append(80)
            else:
                trustworthiness_indicators.append(40)
                suggestions.append("Include contact information for better trustworthiness")
            
            # Price reasonableness (extreme outliers reduce trust)
            price_trust = self._assess_price_trustworthiness(data)
            trustworthiness_indicators.append(price_trust)
            
            # Data completeness as trust indicator
            completeness = len([k for k, v in data.items() if self._field_has_value(data, k)])
            completeness_trust = min(100, completeness * 8)  # More complete = more trustworthy
            trustworthiness_indicators.append(completeness_trust)
            
            # Check for professional listing indicators
            professional_indicators = self._check_professional_indicators(data)
            trustworthiness_indicators.append(professional_indicators)
            
            overall_trustworthiness = statistics.mean(trustworthiness_indicators)
            
            metrics[QualityMetric.SOURCE_RELIABILITY] = overall_trustworthiness
            
            if overall_trustworthiness < 60:
                issues.append("Trustworthiness concerns detected")
                suggestions.append("Verify source reliability and data accuracy")
            
            confidence = min(85, 30 + len(trustworthiness_indicators) * 10)
            
            return QualityScore(
                dimension=QualityDimension.TRUSTWORTHINESS,
                score=overall_trustworthiness,
                confidence=confidence,
                contributing_metrics=metrics,
                issues=issues,
                suggestions=suggestions
            )
            
        except Exception as e:
            logger.error(f"Trustworthiness scoring failed: {e}")
            return QualityScore(
                dimension=QualityDimension.TRUSTWORTHINESS,
                score=50,
                confidence=0,
                contributing_metrics={},
                issues=[f"Trustworthiness scoring error: {str(e)}"],
                suggestions=[]
            )
    
    # Helper methods for quality scoring


    
    # Helper methods for quality scoring

    def _detect_generic_hallucinated_values(self, data: Dict[str, Any]) -> float:
        """Detect hallucinated or generic placeholder values in critical fields

        Returns penalty score (0-100) where higher = more hallucinated data detected
        """
        penalty = 0.0

        # Generic values that indicate LLM hallucination
        generic_make_values = {
            'sailboat', 'boat', 'sailing vessel', 'yacht', 'vessel',
            'unknown', 'n/a', 'na', 'none', 'not specified', 'generic',
            'sail boat', 'sailing boat'
        }

        generic_model_values = {
            'sailboat', 'boat', 'sailing vessel', 'yacht', 'vessel',
            'unknown', 'n/a', 'na', 'none', 'not specified', 'generic',
            'sail boat', 'sailing boat', 'model', 'standard'
        }

        # Patterns that indicate hallucinated model names (e.g., "34-foot Sailing Vessel")
        hallucinated_model_patterns = [
            r'^\d+[- ]?foot',  # "34-foot", "40 foot"
            r'^\d+[\'"]?\s+(foot|ft)',  # "34' foot", "40ft"
            r'sailing\s+vessel',  # "Sailing Vessel"
            r'large\s+\w+',  # "Large Sailboat"
            r'small\s+\w+',  # "Small Boat"
        ]

        # Check make field
        make = data.get('make', '')
        if make and isinstance(make, str):
            make_lower = make.lower().strip()

            if make_lower in generic_make_values:
                penalty += 50  # CRITICAL penalty for generic make
                logger.warning(f"Hallucination detected in make field: '{make}' is a generic placeholder")

            # Check if make is suspiciously short (likely generic)
            if len(make_lower) <= 4 and make_lower in ['boat', 'sail', 'sea']:
                penalty += 40

        # Check model field
        model = data.get('model', '')
        if model and isinstance(model, str):
            model_lower = model.lower().strip()

            if model_lower in generic_model_values:
                penalty += 50  # CRITICAL penalty for generic model
                logger.warning(f"Hallucination detected in model field: '{model}' is a generic placeholder")

            # Check for hallucinated model patterns
            for pattern in hallucinated_model_patterns:
                if re.search(pattern, model_lower, re.IGNORECASE):
                    penalty += 45  # High penalty for pattern-based hallucination
                    logger.warning(f"Hallucination pattern detected in model field: '{model}' matches pattern '{pattern}'")
                    break

        # Check if both make and model are generic (double penalty)
        if make and model and isinstance(make, str) and isinstance(model, str):
            make_lower = make.lower().strip()
            model_lower = model.lower().strip()

            # If make and model are the same generic term (e.g., both "Sailboat")
            if make_lower == model_lower and make_lower in generic_make_values:
                penalty += 30  # Additional penalty for duplicate generic values
                logger.warning(f"Hallucination detected: make and model are both '{make}'")

        return min(100, penalty)  # Cap at 100



    def _field_has_value(self, data: Dict[str, Any], field: str) -> bool:
        """Check if field has a meaningful value"""
        if field not in data:
            return False
        
        value = data[field]
        
        # Check for None or empty values
        if value is None:
            return False
        
        # Check for empty strings or whitespace-only strings
        if isinstance(value, str):
            return len(value.strip()) > 0
        
        # Check for empty lists or dicts
        if isinstance(value, (list, dict)):
            return len(value) > 0
        
        return True
    

    
    def _assess_field_quality(self, field: str, value: Any) -> float:
        """Assess quality of individual field"""
        if field not in self.quality_benchmarks['field_quality_thresholds']:
            return 75  # Default score for fields without specific thresholds
        
        thresholds = self.quality_benchmarks['field_quality_thresholds'][field]
        score = 100
        
        if isinstance(value, str):
            length = len(value.strip())
            
            # Check length constraints
            if 'min_length' in thresholds:
                if length < thresholds['min_length']:
                    score -= 30
            
            if 'max_length' in thresholds:
                if length > thresholds['max_length']:
                    score -= 20
            
            # Check for required content
            if 'must_contain' in thresholds:
                value_lower = value.lower()
                for required in thresholds['must_contain']:
                    if required not in value_lower and not any(char.isdigit() for char in value):
                        score -= 25
        
        elif isinstance(value, (int, float)):
            # Check numeric constraints
            if 'min_value' in thresholds:
                if value < thresholds['min_value']:
                    score -= 40
            
            if 'max_value' in thresholds:
                if value > thresholds['max_value']:
                    score -= 40
        
        return max(0, score)
    

    
    def _validate_field_accuracy(self, field: str, value: Any) -> float:
        """Validate field accuracy against expected patterns"""
        accuracy_score = 100
        
        # Field-specific validation
        if field == 'price':
            if not self._is_valid_price(value):
                accuracy_score -= 50
        
        elif field == 'year':
            if not self._is_valid_year(value):
                accuracy_score -= 60
        
        elif field == 'url':
            if not self._is_valid_url(value):
                accuracy_score -= 70
        
        elif field == 'location':
            if not self._is_valid_location(value):
                accuracy_score -= 30
        
        return max(0, accuracy_score)
    

    
    def _check_data_coherence(self, data: Dict[str, Any]) -> float:
        """Check internal data coherence"""
        coherence_score = 100
        
        # Price-to-length ratio check
        price = extract_numeric_value(data.get('price'))
        length = extract_numeric_value(data.get('length'))
        
        if price and length and length > 0:
            price_per_foot = price / length
            ratio_range = self.quality_benchmarks['data_coherence_rules']['price_length_ratio']
            
            if not (ratio_range['min'] <= price_per_foot <= ratio_range['max']):
                coherence_score -= 20
        
        # Year vs condition coherence
        year = extract_numeric_value(data.get('year'))
        condition = str(data.get('condition', '')).lower()
        
        if year and condition:
            current_year = datetime.now().year
            age = current_year - year
            
            if age > 30 and 'new' in condition:
                coherence_score -= 15
            elif age < 5 and 'poor' in condition:
                coherence_score -= 10
        
        return max(0, coherence_score)
    

    
    def _check_price_consistency(self, data: Dict[str, Any]) -> Optional[float]:
        """Check price consistency"""
        price = data.get('price')
        if not price:
            return None
        
        # Basic reasonableness check
        price_num = extract_numeric_value(price)
        if price_num:
            if 1000 <= price_num <= 10000000:  # Reasonable boat price range
                return 100
            else:
                return 30  # Suspicious price
        
        return 50  # Could not validate
    

    
    def _check_dimension_consistency(self, data: Dict[str, Any]) -> Optional[float]:
        """Check dimension consistency"""
        length = extract_numeric_value(data.get('length'))
        beam = extract_numeric_value(data.get('beam'))
        
        if not length:
            return None
        
        consistency_score = 100
        
        if beam:
            beam_ratio = beam / length
            if not (0.15 <= beam_ratio <= 0.6):  # Typical beam/length ratios
                consistency_score -= 30
        
        return consistency_score
    

    
    def _check_temporal_consistency(self, data: Dict[str, Any]) -> Optional[float]:
        """Check temporal consistency"""
        year = extract_numeric_value(data.get('year'))
        if not year:
            return None
        
        current_year = datetime.now().year
        if 1900 <= year <= current_year + 2:
            return 100
        else:
            return 20  # Invalid year
    

    
    def _check_location_consistency(self, data: Dict[str, Any]) -> Optional[float]:
        """Check location consistency"""
        location = data.get('location')
        if not location:
            return None
        
        location_str = str(location).strip()
        if len(location_str) >= 5 and (',' in location_str or ' ' in location_str):
            return 100
        else:
            return 60  # Minimal location info
    

    
    def _check_content_uniqueness(self, data: Dict[str, Any]) -> float:
        """Check for content uniqueness (no excessive duplication)"""
        text_values = [str(v) for v in data.values() if isinstance(v, str) and len(str(v)) > 10]
        
        if len(text_values) < 2:
            return 100  # Not enough text to check
        
        # Check for excessive similarity between fields
        similar_pairs = 0
        total_pairs = 0
        
        for i, text1 in enumerate(text_values):
            for text2 in text_values[i+1:]:
                similarity = text_similarity(text1, text2)
                total_pairs += 1
                
                if similarity > 0.8:  # Very similar content
                    similar_pairs += 1
        
        if total_pairs == 0:
            return 100
        
        similarity_ratio = similar_pairs / total_pairs
        return max(0, 100 - (similarity_ratio * 100))
    

    
    def _calculate_information_density(self, data: Dict[str, Any]) -> float:
        """Calculate information density score"""
        total_content = 0
        meaningful_content = 0
        
        for field, value in data.items():
            if isinstance(value, str) and len(value.strip()) > 0:
                total_content += len(value)
                # Estimate meaningful content (not just spaces/punctuation)
                meaningful_chars = len(re.sub(r'[^\w]', '', value))
                meaningful_content += meaningful_chars
        
        if total_content == 0:
            return 0
        
        density_ratio = meaningful_content / total_content
        return min(100, density_ratio * 120)  # Boost score for high density
    

    
    def _assess_url_trustworthiness(self, url: str) -> float:
        """Assess URL trustworthiness"""
        if not url:
            return 0
        
        trust_score = 70  # Base score
        
        # HTTPS adds trust
        if url.startswith('https://'):
            trust_score += 20
        
        # Known boat sites add trust
        trusted_domains = [
            'yachtworld.com', 'boattrader.com', 'boats.com',
            'sailboatlistings.com', 'boatsbrokerage.com'
        ]
        
        if any(domain in url.lower() for domain in trusted_domains):
            trust_score += 30
        
        # Long random paths may indicate less trust
        if len(url) > 150:
            trust_score -= 10
        
        return min(100, max(0, trust_score))
    

    
    def _assess_price_trustworthiness(self, data: Dict[str, Any]) -> float:
        """Assess price trustworthiness based on other data"""
        price = extract_numeric_value(data.get('price'))
        if not price:
            return 50  # Neutral if no price
        
        # Extremely low or high prices are suspicious
        if price < 5000 or price > 5000000:
            return 30
        
        # Check against other indicators
        year = extract_numeric_value(data.get('year'))
        length = extract_numeric_value(data.get('length'))
        
        if year and length:
            # Very rough price estimation for trustworthiness
            estimated_min = (datetime.now().year - year + 10) * length * 100
            estimated_max = (datetime.now().year - year + 10) * length * 1000
            
            if estimated_min <= price <= estimated_max:
                return 90
            else:
                return 60
        
        return 75  # Reasonable default
    

    
    def _check_professional_indicators(self, data: Dict[str, Any]) -> float:
        """Check for professional listing indicators"""
        professional_score = 50  # Base score
        
        # Multiple images suggest professional listing
        images = data.get('images', [])
        if isinstance(images, list) and len(images) >= 5:
            professional_score += 20
        
        # Detailed description
        description = str(data.get('description', ''))
        if len(description) > 200:
            professional_score += 15
        
        # Contact information
        contact = data.get('contact', {})
        if isinstance(contact, dict) and len(contact) >= 2:
            professional_score += 15
        
        # Detailed specifications
        specs = ['beam', 'draft', 'displacement', 'engine', 'features']
        spec_count = sum(1 for spec in specs if self._field_has_value(data, spec))
        professional_score += spec_count * 2
        
        return min(100, professional_score)
    
    # Utility methods


    
    # Utility methods

    def _is_valid_price(self, price: Any) -> bool:
        """Check if price is valid"""
        price_num = extract_numeric_value(price)
        return price_num is not None and 0 < price_num < 50000000
    

    
    def _is_valid_year(self, year: Any) -> bool:
        """Check if year is valid"""
        year_num = extract_numeric_value(year)
        return year_num is not None and 1900 <= year_num <= datetime.now().year + 2
    

    
    def _is_valid_url(self, url: Any) -> bool:
        """Check if URL is valid"""
        if not isinstance(url, str):
            return False
        
        url_pattern = re.compile(
            r'^https?://'
            r'(?:(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z]{2,6}\.?|'
            r'localhost|'
            r'\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})'
            r'(?::\d+)?'
            r'(?:/?|[/?]\S+)$', re.IGNORECASE)
        
        return bool(url_pattern.match(url))
    

    
    def _is_valid_location(self, location: Any) -> bool:
        """Check if location is valid"""
        if not isinstance(location, str):
            return False
        
        location = location.strip()
        return len(location) >= 3 and not location.lower() in ['n/a', 'tbd', 'unknown']
    

    
    def _parse_date(self, date_str: str) -> Optional[datetime]:
        """Parse date string in various formats"""
        date_formats = [
            '%Y-%m-%d',
            '%m/%d/%Y',
            '%d/%m/%Y',
            '%Y-%m-%d %H:%M:%S',
            '%Y-%m-%dT%H:%M:%S',
            '%Y-%m-%dT%H:%M:%SZ'
        ]
        
        for fmt in date_formats:
            try:
                return datetime.strptime(date_str, fmt)
            except ValueError:
                continue
        
        return None
    
