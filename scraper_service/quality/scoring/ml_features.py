"""ML feature extraction & schema/market analysis

Auto-extracted from extraction_quality_scorer.py during the P5
large-file split. Behavior is unchanged; this module is a mixin
consumed by ExtractionQualityScorer so the orchestrator stays under
1500 LOC.
"""

from __future__ import annotations

import re
from datetime import datetime
from typing import Any, Dict, Optional, Tuple

import structlog

logger = structlog.get_logger(__name__)
from utils.data_utils import extract_domain, extract_numeric_value

from .._scorer_types import (
    OverallQualityAssessment,
)


class MlFeaturesMixin:
    """Readability, sentiment, density, outlier, schema-compliance and market-reasonableness feature extractors used by ML scoring."""

    
    async def _extract_ml_features(
        self, 
        data: Dict[str, Any], 
        metadata: Optional[Dict[str, Any]]
    ) -> Dict[str, Any]:
        """Extract machine learning features from data"""
        features = {
            'text_features': {},
            'numerical_features': {},
            'structural_features': {},
            'domain_features': {},
            'meta_features': {}
        }
        
        # Text features
        if self.ml_features['text_features']['readability_metrics']:
            features['text_features']['readability'] = await self._calculate_readability_features(data)
        
        if self.ml_features['text_features']['sentiment_analysis']:
            features['text_features']['sentiment'] = await self._calculate_sentiment_features(data)
        
        if self.ml_features['text_features']['information_density']:
            features['text_features']['info_density'] = await self._calculate_information_density_features(data)
        
        # Numerical features
        if self.ml_features['numerical_features']['outlier_detection']:
            features['numerical_features']['outliers'] = await self._detect_numerical_outliers(data)
        
        if self.ml_features['numerical_features']['distribution_analysis']:
            features['numerical_features']['distributions'] = await self._analyze_value_distributions(data)
        
        # Structural features
        if self.ml_features['structural_features']['schema_compliance']:
            features['structural_features']['schema'] = await self._analyze_schema_compliance(data)
        
        # Domain-specific features
        if self.ml_features['domain_features']['market_reasonableness']:
            features['domain_features']['market'] = await self._analyze_market_reasonableness(data)
        
        # Meta features from extraction process
        if metadata:
            features['meta_features'] = await self._extract_meta_features(metadata)
        
        return features
    

    
    async def _calculate_readability_features(self, data: Dict[str, Any]) -> Dict[str, float]:
        """Calculate text readability features"""
        features = {}
        
        # Combine text fields
        text_content = self._get_combined_text_content(data)
        
        if not text_content:
            return features
        
        # Basic readability metrics
        sentences = len([s for s in text_content.split('.') if s.strip()])
        words = len(text_content.split())
        
        if sentences > 0 and words > 0:
            # Average words per sentence
            features['avg_words_per_sentence'] = words / sentences
            
            # Average characters per word
            chars = len([c for c in text_content if c.isalnum()])
            features['avg_chars_per_word'] = chars / words if words > 0 else 0
            
            # Sentence complexity (simple heuristic)
            complex_sentences = len([s for s in text_content.split('.') if s.count(',') > 2])
            features['sentence_complexity'] = complex_sentences / sentences if sentences > 0 else 0
            
            # Technical term density (boat-specific)
            boat_terms = ['beam', 'draft', 'hull', 'keel', 'mast', 'rigging', 'galley', 'berth']
            technical_count = sum(1 for term in boat_terms if term.lower() in text_content.lower())
            features['technical_density'] = technical_count / words if words > 0 else 0
        
        return features
    

    
    async def _calculate_sentiment_features(self, data: Dict[str, Any]) -> Dict[str, float]:
        """Calculate sentiment analysis features"""
        features = {}
        
        text_content = self._get_combined_text_content(data)
        
        if not text_content:
            return features
        
        # Simple sentiment analysis based on positive/negative words
        positive_words = [
            'excellent', 'beautiful', 'pristine', 'perfect', 'amazing', 'fantastic',
            'wonderful', 'great', 'superb', 'outstanding', 'immaculate', 'stunning'
        ]
        
        negative_words = [
            'poor', 'bad', 'terrible', 'awful', 'damaged', 'broken', 'needs work',
            'rough', 'project', 'repair', 'issues', 'problems', 'worn'
        ]
        
        text_lower = text_content.lower()
        words = text_lower.split()
        
        positive_count = sum(1 for word in positive_words if word in text_lower)
        negative_count = sum(1 for word in negative_words if word in text_lower)
        
        total_words = len(words)
        
        features['positive_sentiment'] = positive_count / total_words if total_words > 0 else 0
        features['negative_sentiment'] = negative_count / total_words if total_words > 0 else 0
        features['sentiment_balance'] = (positive_count - negative_count) / max(1, positive_count + negative_count)
        
        # Sales language detection
        sales_words = ['must see', 'don\'t miss', 'rare find', 'motivated seller', 'reduced price']
        sales_count = sum(1 for phrase in sales_words if phrase in text_lower)
        features['sales_language_density'] = sales_count / max(1, len(text_content.split('.')))
        
        return features
    

    
    async def _calculate_information_density_features(self, data: Dict[str, Any]) -> Dict[str, float]:
        """Calculate information density features"""
        features = {}
        
        # Total information content
        total_fields = len(data)
        populated_fields = len([v for v in data.values() if v is not None and str(v).strip()])
        
        features['field_population_ratio'] = populated_fields / total_fields if total_fields > 0 else 0
        
        # Text information density
        text_content = self._get_combined_text_content(data)
        if text_content:
            unique_words = len(set(text_content.lower().split()))
            total_words = len(text_content.split())
            features['vocabulary_diversity'] = unique_words / total_words if total_words > 0 else 0
            
            # Specification density
            spec_keywords = ['length', 'beam', 'draft', 'displacement', 'engine', 'fuel', 'year']
            spec_mentions = sum(1 for keyword in spec_keywords if keyword in text_content.lower())
            features['specification_density'] = spec_mentions / len(spec_keywords)
        
        # Numerical field completeness
        numerical_fields = ['price', 'year', 'length', 'beam', 'draft']
        numerical_present = sum(1 for field in numerical_fields if field in data and data[field])
        features['numerical_completeness'] = numerical_present / len(numerical_fields)
        
        return features
    

    
    async def _detect_numerical_outliers(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Detect numerical outliers in boat data"""
        outliers = {}
        
        # Price outlier detection
        price = extract_numeric_value(data.get('price'))
        length = extract_numeric_value(data.get('length'))
        year = extract_numeric_value(data.get('year'))
        
        if price and length:
            price_per_foot = price / length
            
            # Define reasonable ranges based on boat market data
            if length < 25:  # Small boats
                reasonable_range = (100, 8000)
            elif length < 40:  # Medium boats
                reasonable_range = (200, 15000)
            else:  # Large boats
                reasonable_range = (500, 50000)
            
            outliers['price_per_foot'] = {
                'value': price_per_foot,
                'is_outlier': not (reasonable_range[0] <= price_per_foot <= reasonable_range[1]),
                'severity': self._calculate_outlier_severity(price_per_foot, reasonable_range)
            }
        
        # Year outlier detection
        if year:
            current_year = datetime.now().year
            age = current_year - year
            
            outliers['age'] = {
                'value': age,
                'is_outlier': age < 0 or age > 100,
                'severity': max(0, abs(age - 25) / 25) if age >= 0 else 1.0
            }
        
        # Dimension outlier detection
        if length:
            outliers['length'] = {
                'value': length,
                'is_outlier': length < 10 or length > 200,
                'severity': self._calculate_outlier_severity(length, (15, 100))
            }
        
        return outliers
    

    
    async def _analyze_value_distributions(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Analyze value distributions for anomaly detection"""
        distributions = {}
        
        # Analyze price distribution characteristics
        price = extract_numeric_value(data.get('price'))
        if price:
            # Round price to meaningful buckets
            price_bucket = self._get_price_bucket(price)
            distributions['price_bucket'] = price_bucket
            
            # Price digit analysis (round numbers are more suspicious)
            price_str = str(int(price))
            trailing_zeros = len(price_str) - len(price_str.rstrip('0'))
            distributions['price_roundness'] = trailing_zeros / len(price_str)
        
        # Analyze text length distributions
        text_fields = ['title', 'description']
        for field in text_fields:
            if field in data and data[field]:
                text_length = len(str(data[field]))
                distributions[f'{field}_length'] = {
                    'value': text_length,
                    'category': self._categorize_text_length(text_length, field)
                }
        
        return distributions
    

    
    async def _analyze_schema_compliance(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Analyze schema compliance and data structure quality"""
        compliance = {}
        
        # Required fields presence
        required_fields = ['title', 'price', 'year', 'length']
        missing_required = [field for field in required_fields if not data.get(field)]
        compliance['required_fields_missing'] = missing_required
        compliance['required_compliance_rate'] = (len(required_fields) - len(missing_required)) / len(required_fields)
        
        # Data type consistency
        expected_types = {
            'price': (int, float, str),
            'year': (int, str),
            'length': (int, float, str),
            'beam': (int, float, str),
            'images': (list, str)
        }
        
        type_violations = []
        for field, expected_type in expected_types.items():
            if field in data and data[field] is not None:
                if not isinstance(data[field], expected_type):
                    type_violations.append(field)
        
        compliance['type_violations'] = type_violations
        compliance['type_compliance_rate'] = (len(expected_types) - len(type_violations)) / len(expected_types)
        
        # Format compliance
        format_issues = []
        
        # URL format check
        if 'url' in data and data['url']:
            if not self._is_valid_url_format(data['url']):
                format_issues.append('url_format')
        
        # Email format check (if present in contact)
        contact = data.get('contact', {})
        if isinstance(contact, dict) and 'email' in contact:
            if not self._is_valid_email_format(contact['email']):
                format_issues.append('email_format')
        
        compliance['format_issues'] = format_issues
        
        return compliance
    

    
    async def _analyze_market_reasonableness(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Analyze market reasonableness of boat data"""
        market_analysis = {}
        
        price = extract_numeric_value(data.get('price'))
        year = extract_numeric_value(data.get('year'))
        length = extract_numeric_value(data.get('length'))
        make = data.get('make', '').lower()
        
        if all([price, year, length]):
            # Calculate depreciation reasonableness
            current_year = datetime.now().year
            age = current_year - year
            
            # Estimate expected depreciation
            if make in ['catalina', 'hunter', 'beneteau', 'jeanneau']:  # Popular production boats
                annual_depreciation = 0.05  # 5% per year
            else:  # Custom or less common boats
                annual_depreciation = 0.03  # 3% per year
            
            # Estimate original price (very rough)
            estimated_original_price = length * 3000  # $3000 per foot baseline
            expected_current_price = estimated_original_price * ((1 - annual_depreciation) ** age)
            
            price_ratio = price / expected_current_price if expected_current_price > 0 else 1
            
            market_analysis['price_reasonableness'] = {
                'ratio_to_expected': price_ratio,
                'is_reasonable': 0.3 <= price_ratio <= 3.0,
                'confidence': 0.6  # Low confidence due to rough estimation
            }
            
            # Condition vs price alignment
            condition = data.get('condition', '').lower()
            if condition:
                condition_multiplier = {
                    'excellent': 1.2, 'very good': 1.1, 'good': 1.0,
                    'fair': 0.8, 'poor': 0.5
                }.get(condition, 1.0)
                
                adjusted_expected_price = expected_current_price * condition_multiplier
                adjusted_ratio = price / adjusted_expected_price if adjusted_expected_price > 0 else 1
                
                market_analysis['condition_price_alignment'] = {
                    'ratio': adjusted_ratio,
                    'is_aligned': 0.7 <= adjusted_ratio <= 1.5
                }
        
        return market_analysis
    

    
    async def _extract_meta_features(self, metadata: Dict[str, Any]) -> Dict[str, Any]:
        """Extract features from extraction metadata"""
        meta_features = {}
        
        # Extraction timing features
        if 'extraction_time_ms' in metadata:
            extraction_time = metadata['extraction_time_ms']
            meta_features['extraction_speed'] = 'fast' if extraction_time < 1000 else 'slow'
        
        # Source reliability features
        if 'source_url' in metadata:
            source_url = metadata['source_url']
            meta_features['source_domain'] = extract_domain(source_url)
            meta_features['source_trustworthiness'] = self._assess_source_trustworthiness(source_url)
        
        # Extraction method features
        if 'extraction_method' in metadata:
            meta_features['extraction_method'] = metadata['extraction_method']
        
        # Error indicators
        if 'errors' in metadata:
            meta_features['error_count'] = len(metadata['errors'])
            meta_features['has_errors'] = len(metadata['errors']) > 0
        
        return meta_features
    

    
    async def _apply_ml_adjustments(
        self, 
        base_assessment: OverallQualityAssessment, 
        ml_features: Dict[str, Any]
    ) -> Dict[str, float]:
        """Apply ML-based adjustments to quality scores"""
        adjustments = {}
        
        # Text quality adjustments
        text_features = ml_features.get('text_features', {})
        
        # Readability adjustment
        readability = text_features.get('readability', {})
        if readability:
            avg_words_per_sentence = readability.get('avg_words_per_sentence', 15)
            if avg_words_per_sentence > 25:  # Too complex
                adjustments['readability_penalty'] = -5
            elif avg_words_per_sentence < 5:  # Too simple
                adjustments['readability_penalty'] = -3
            else:
                adjustments['readability_bonus'] = 2
        
        # Sentiment adjustment
        sentiment = text_features.get('sentiment', {})
        if sentiment:
            sentiment_balance = sentiment.get('sentiment_balance', 0)
            if sentiment_balance < -0.5:  # Too negative
                adjustments['sentiment_penalty'] = -10
            elif sentiment_balance > 0.3:  # Appropriately positive
                adjustments['sentiment_bonus'] = 5
        
        # Outlier detection adjustments
        numerical_features = ml_features.get('numerical_features', {})
        outliers = numerical_features.get('outliers', {})
        
        for field, outlier_info in outliers.items():
            if outlier_info.get('is_outlier', False):
                severity = outlier_info.get('severity', 0)
                adjustments[f'{field}_outlier_penalty'] = -severity * 15
        
        # Schema compliance adjustments
        structural_features = ml_features.get('structural_features', {})
        schema = structural_features.get('schema', {})
        
        if schema:
            compliance_rate = schema.get('required_compliance_rate', 1.0)
            if compliance_rate < 1.0:
                adjustments['schema_penalty'] = -(1 - compliance_rate) * 20
        
        # Market reasonableness adjustments
        domain_features = ml_features.get('domain_features', {})
        market = domain_features.get('market', {})
        
        if market and 'price_reasonableness' in market:
            price_reasonable = market['price_reasonableness']
            if not price_reasonable.get('is_reasonable', True):
                adjustments['market_penalty'] = -15
        
        return adjustments
    

    
    # Helper methods for ML features
    
    def _get_combined_text_content(self, data: Dict[str, Any]) -> str:
        """Combine all text content from data"""
        text_fields = ['title', 'description', 'make', 'model', 'features']
        text_parts = []
        
        for field in text_fields:
            value = data.get(field)
            if value:
                if isinstance(value, list):
                    text_parts.append(' '.join(str(v) for v in value))
                else:
                    text_parts.append(str(value))
        
        return ' '.join(text_parts)
    

    
    def _calculate_outlier_severity(self, value: float, reasonable_range: Tuple[float, float]) -> float:
        """Calculate outlier severity (0-1)"""
        min_val, max_val = reasonable_range
        range_size = max_val - min_val
        
        if value < min_val:
            deviation = min_val - value
            return min(1.0, deviation / range_size)
        elif value > max_val:
            deviation = value - max_val
            return min(1.0, deviation / range_size)
        else:
            return 0.0
    

    
    def _get_price_bucket(self, price: float) -> str:
        """Get price bucket for distribution analysis"""
        if price < 10000:
            return 'under_10k'
        elif price < 25000:
            return '10k_25k'
        elif price < 50000:
            return '25k_50k'
        elif price < 100000:
            return '50k_100k'
        elif price < 250000:
            return '100k_250k'
        else:
            return 'over_250k'
    

    
    def _categorize_text_length(self, length: int, field: str) -> str:
        """Categorize text length for distribution analysis"""
        if field == 'title':
            if length < 20:
                return 'short'
            elif length < 80:
                return 'normal'
            else:
                return 'long'
        elif field == 'description':
            if length < 100:
                return 'short'
            elif length < 500:
                return 'normal'
            elif length < 1500:
                return 'long'
            else:
                return 'very_long'
        else:
            return 'unknown'
    

    
    def _is_valid_url_format(self, url: str) -> bool:
        """Check URL format validity"""
        return self._is_valid_url(url)
    

    
    def _is_valid_email_format(self, email: str) -> bool:
        """Check email format validity"""
        pattern = r'^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$'
        return bool(re.match(pattern, email))
    

    
    def _assess_source_trustworthiness(self, url: str) -> float:
        """Assess source trustworthiness based on URL"""
        return self._assess_url_trustworthiness(url) / 100.0
    
