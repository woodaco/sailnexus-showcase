"""
Extraction Quality Scorer
Advanced quality scoring system for extracted sailboat data using multiple metrics.
Provides quality assessment with machine learning-based scoring.
"""

import time
import statistics
from typing import Dict, List, Optional, Any
from datetime import datetime

# Public dataclass/enum re-exports — defined in _scorer_types.py to break the
# orchestrator ↔ mixin circular import. Importers continue to use:
#   from quality.extraction_quality_scorer import QualityDimension, ...
from ._scorer_types import (  # noqa: F401
    OverallQualityAssessment,
    QualityDimension,
    QualityMetric,
    QualityScore,
)
from .scoring import DimensionScorersMixin, MlFeaturesMixin

import structlog

logger = structlog.get_logger(__name__)
class ExtractionQualityScorer(
    DimensionScorersMixin,
    MlFeaturesMixin,
):
    """Advanced quality scoring system for extracted sailboat data"""
    
    
    def __init__(self):
        self.quality_history = []
        self.quality_benchmarks = self._initialize_benchmarks()
        self.scoring_weights = self._initialize_scoring_weights()
        self.field_importance = self._initialize_field_importance()
        self.ml_features = self._initialize_ml_features()
        self.performance_metrics = {
            'total_scores_calculated': 0,
            'avg_processing_time_ms': 0,
            'avg_overall_score': 0.0,
            'quality_distribution': {'A': 0, 'B': 0, 'C': 0, 'D': 0, 'F': 0},
            'dimension_averages': {dim.value: 0.0 for dim in QualityDimension},
            'ml_predictions_accuracy': 0.0,
            'outlier_detection_rate': 0.0,
            'automated_corrections': 0
        }
        
        
    def _initialize_benchmarks(self) -> Dict[str, Any]:
        """Initialize quality benchmarks"""
        return {
            'excellent_threshold': 90.0,
            'good_threshold': 75.0,
            'acceptable_threshold': 50.0,  # Lowered to allow sailboat listings with 48-67 scores
            'poor_threshold': 40.0,
            'minimum_fields': {
                'critical': ['title', 'price', 'year', 'length', 'location', 'url'],
                'important': ['make', 'model', 'description', 'images'],
                'nice_to_have': ['beam', 'draft', 'engine', 'features', 'contact']
            },
            'field_quality_thresholds': {
                'title': {'min_length': 10, 'max_length': 200, 'must_contain': ['year', 'length']},
                'price': {'min_value': 1000, 'max_value': 10000000, 'format_indicators': ['$', 'USD', 'price']},
                'description': {'min_length': 50, 'max_length': 5000, 'richness_indicators': ['condition', 'features', 'history']},
                'year': {'min_value': 1900, 'max_value': datetime.now().year + 2},
                'length': {'min_value': 15, 'max_value': 300, 'units_required': True}
            },
            'data_coherence_rules': {
                'price_length_ratio': {'min': 500, 'max': 20000},  # Price per foot
                'year_condition_alignment': True,
                'location_consistency': True,
                'dimension_proportions': True
            }
        }
    
    
    def _initialize_scoring_weights(self) -> Dict[QualityDimension, float]:
        """Initialize scoring weights for each quality dimension - optimized for sailboat content"""
        return {
            QualityDimension.COMPLETENESS: 0.30,      # 30% - How complete is the data (increased for boats)
            QualityDimension.ACCURACY: 0.20,          # 20% - How accurate/valid is the data
            QualityDimension.CONSISTENCY: 0.10,       # 10% - Internal consistency (reduced - boat data varies)
            QualityDimension.RICHNESS: 0.20,          # 20% - Information richness/detail (increased for boats)
            QualityDimension.FRESHNESS: 0.05,         # 5% - How recent/current is the data (reduced importance)
            QualityDimension.TRUSTWORTHINESS: 0.15    # 15% - Source reliability/trust indicators
        }
    
    
    def _initialize_ml_features(self) -> Dict[str, Any]:
        """Initialize machine learning feature extractors for quality scoring"""
        return {
            'text_features': {
                'readability_metrics': True,
                'sentiment_analysis': True,
                'information_density': True,
                'language_quality': True
            },
            'numerical_features': {
                'outlier_detection': True,
                'distribution_analysis': True,
                'correlation_analysis': True,
                'trend_analysis': True
            },
            'structural_features': {
                'schema_compliance': True,
                'data_type_consistency': True,
                'relationship_integrity': True,
                'format_standardization': True
            },
            'domain_features': {
                'market_reasonableness': True,
                'boat_specification_validity': True,
                'price_prediction_confidence': True,
                'condition_alignment': True
            }
        }
    
    
    def _initialize_field_importance(self) -> Dict[str, float]:
        """Initialize field importance weights"""
        return {
            # Critical fields (high impact)
            'title': 1.0,
            'price': 1.0,
            'year': 1.0,
            'length': 1.0,
            'length_overall': 1.0,  # Boat-specific field
            'location': 0.9,
            'url': 0.8,
            
            # Important fields (medium impact) - boat-focused
            'make': 0.8,
            'model': 0.8,
            'description': 0.7,
            'images': 0.7,
            'beam': 0.7,  # Increased for boats
            'draft': 0.7,  # Increased for boats
            
            # Nice-to-have fields (lower impact) - enhanced for boats
            'engine': 0.5,
            'fuel_type': 0.5,
            'hull_material': 0.6,  # Important for boats
            'features': 0.6,
            'contact': 0.4,
            'condition': 0.6,
            'displacement': 0.6,  # Important for sailboats
            'boat_type': 0.6,  # Important for classification
            'listing_date': 0.3,
            
            # Additional boat-specific fields
            'source_url': 0.8,  # Alternative name for url
            'keel_type': 0.5,
            'rigging_type': 0.5,
            'sail_area': 0.4,
            'ballast': 0.4,
            'designer': 0.3,
            'builder': 0.3
        }
    
    
    async def calculate_quality_score(self, extracted_data: Dict[str, Any], extraction_metadata: Optional[Dict[str, Any]] = None) -> OverallQualityAssessment:
        """Calculate quality score for extracted data"""
        start_time = time.time()
        
        try:
            # Calculate scores for each quality dimension
            dimension_scores = {}
            
            dimension_scores[QualityDimension.COMPLETENESS] = await self._score_completeness(extracted_data)
            dimension_scores[QualityDimension.ACCURACY] = await self._score_accuracy(extracted_data)
            dimension_scores[QualityDimension.CONSISTENCY] = await self._score_consistency(extracted_data)
            dimension_scores[QualityDimension.RICHNESS] = await self._score_richness(extracted_data)
            dimension_scores[QualityDimension.FRESHNESS] = await self._score_freshness(extracted_data, extraction_metadata)
            dimension_scores[QualityDimension.TRUSTWORTHINESS] = await self._score_trustworthiness(extracted_data, extraction_metadata)
            
            # Calculate weighted overall score
            overall_score = sum(
                score.score * self.scoring_weights[dimension]
                for dimension, score in dimension_scores.items()
            )
            
            # Calculate overall confidence
            overall_confidence = statistics.mean([score.confidence for score in dimension_scores.values()])
            
            # Determine quality grade
            quality_grade = self._determine_quality_grade(overall_score)
            
            # Determine if acceptable
            is_acceptable = overall_score >= self.quality_benchmarks['acceptable_threshold']
            
            # Collect critical issues
            critical_issues = []
            for score in dimension_scores.values():
                critical_issues.extend([issue for issue in score.issues if 'critical' in issue.lower()])
            
            # Generate improvement recommendations
            improvement_recommendations = self._generate_improvement_recommendations(dimension_scores)
            
            processing_time = (time.time() - start_time) * 1000
            
            assessment = OverallQualityAssessment(
                overall_score=overall_score,
                confidence=overall_confidence,
                dimension_scores=dimension_scores,
                quality_grade=quality_grade,
                is_acceptable=is_acceptable,
                critical_issues=critical_issues,
                improvement_recommendations=improvement_recommendations,
                processing_time_ms=processing_time
            )
            
            # Update metrics and history
            self._update_metrics(assessment)
            
            return assessment
            
        except Exception as e:
            logger.error(f"Quality score calculation failed: {e}")
            # Return a basic assessment with error information
            return OverallQualityAssessment(
                overall_score=0.0,
                confidence=0.0,
                dimension_scores={},
                quality_grade='F',
                is_acceptable=False,
                critical_issues=[f"Quality calculation failed: {str(e)}"],
                improvement_recommendations=["Fix data extraction errors"],
                processing_time_ms=(time.time() - start_time) * 1000
            )
    
    
    async def calculate_ml_quality_score(
        self,
        extracted_data: Dict[str, Any],
        extraction_metadata: Optional[Dict[str, Any]] = None,
        use_ml_predictions: bool = True
    ) -> OverallQualityAssessment:
        """Calculate quality score with machine learning enhancements"""
        
        # Get base assessment
        base_assessment = await self.calculate_quality_score(extracted_data, extraction_metadata)
        
        if not use_ml_predictions:
            return base_assessment
        
        try:
            # Extract ML features
            ml_features = await self._extract_ml_features(extracted_data, extraction_metadata)
            
            # Apply ML-based adjustments
            ml_adjustments = await self._apply_ml_adjustments(base_assessment, ml_features)
            
            # Create enhanced assessment
            enhanced_assessment = await self._create_assessment(
                base_assessment, ml_features, ml_adjustments
            )
            
            return enhanced_assessment
            
        except Exception as e:
            logger.warning(f"ML enhancement failed, returning base assessment: {e}")
            return base_assessment
    
    
    async def _create_assessment(
        self,
        base_assessment: OverallQualityAssessment,
        ml_features: Dict[str, Any],
        ml_adjustments: Dict[str, float]
    ) -> OverallQualityAssessment:
        """Create enhanced quality assessment with ML improvements"""
        
        # Calculate total adjustment
        total_adjustment = sum(ml_adjustments.values())
        
        # Apply adjustment to overall score
        enhanced_score = max(0, min(100, base_assessment.overall_score + total_adjustment))
        
        # Update quality grade
        enhanced_grade = self._determine_quality_grade(enhanced_score)
        
        # Add ML insights to recommendations
        ml_recommendations = []
        
        for adjustment_key, adjustment_value in ml_adjustments.items():
            if adjustment_value < 0:  # Penalty
                if 'outlier' in adjustment_key:
                    ml_recommendations.append(f"Review {adjustment_key.replace('_outlier_penalty', '')} value - detected as outlier")
                elif 'sentiment' in adjustment_key:
                    ml_recommendations.append("Consider more balanced language in descriptions")
                elif 'schema' in adjustment_key:
                    ml_recommendations.append("Improve data structure compliance")
                elif 'market' in adjustment_key:
                    ml_recommendations.append("Verify pricing against market expectations")
        
        # Create enhanced assessment
        enhanced_assessment = OverallQualityAssessment(
            overall_score=enhanced_score,
            confidence=base_assessment.confidence,
            dimension_scores=base_assessment.dimension_scores,
            quality_grade=enhanced_grade,
            is_acceptable=enhanced_score >= self.quality_benchmarks['acceptable_threshold'],
            critical_issues=base_assessment.critical_issues,
            improvement_recommendations=base_assessment.improvement_recommendations + ml_recommendations,
            processing_time_ms=base_assessment.processing_time_ms,
            timestamp=base_assessment.timestamp
        )
        
        # Add ML metadata
        enhanced_assessment.metadata = {
            'ml_enhanced': True,
            'ml_adjustment': total_adjustment,
            'ml_features_used': list(ml_features.keys()),
            'base_score': base_assessment.overall_score
        }
        
        return enhanced_assessment
    
    # Helper methods for ML features
    
    
    def _determine_quality_grade(self, score: float) -> str:
        """Determine quality grade based on score"""
        if score >= 90:
            return 'A'
        elif score >= 75:
            return 'B'
        elif score >= 60:
            return 'C'
        elif score >= 40:
            return 'D'
        else:
            return 'F'
    
    
    def _generate_improvement_recommendations(self, dimension_scores: Dict[QualityDimension, QualityScore]) -> List[str]:
        """Generate improvement recommendations based on dimension scores"""
        recommendations = []
        
        # Priority order for improvements
        priority_dimensions = [
            (QualityDimension.COMPLETENESS, 80),
            (QualityDimension.ACCURACY, 75),
            (QualityDimension.CONSISTENCY, 70),
            (QualityDimension.TRUSTWORTHINESS, 65),
            (QualityDimension.RICHNESS, 60),
            (QualityDimension.FRESHNESS, 50)
        ]
        
        for dimension, threshold in priority_dimensions:
            if dimension in dimension_scores:
                score = dimension_scores[dimension]
                if score.score < threshold:
                    recommendations.extend(score.suggestions)
                    
                    # Add dimension-specific recommendations
                    if dimension == QualityDimension.COMPLETENESS and score.score < 70:
                        recommendations.append("Focus on capturing all required fields")
                    elif dimension == QualityDimension.ACCURACY and score.score < 70:
                        recommendations.append("Implement better data validation and cleaning")
                    elif dimension == QualityDimension.CONSISTENCY and score.score < 70:
                        recommendations.append("Add cross-field validation rules")
        
        # Remove duplicates while preserving order
        seen = set()
        unique_recommendations = []
        for rec in recommendations:
            if rec not in seen:
                seen.add(rec)
                unique_recommendations.append(rec)
        
        return unique_recommendations[:10]  # Limit to top 10 recommendations
    
    
    def _update_metrics(self, assessment: OverallQualityAssessment):
        """Update performance metrics"""
        self.performance_metrics['total_scores_calculated'] += 1
        
        # Update averages
        count = self.performance_metrics['total_scores_calculated']
        
        # Processing time average
        current_avg_time = self.performance_metrics['avg_processing_time_ms']
        new_avg_time = ((current_avg_time * (count - 1)) + assessment.processing_time_ms) / count
        self.performance_metrics['avg_processing_time_ms'] = new_avg_time
        
        # Overall score average
        current_avg_score = self.performance_metrics['avg_overall_score']
        new_avg_score = ((current_avg_score * (count - 1)) + assessment.overall_score) / count
        self.performance_metrics['avg_overall_score'] = new_avg_score
        
        # Quality grade distribution
        self.performance_metrics['quality_distribution'][assessment.quality_grade] += 1
        
        # Dimension averages
        for dimension, score in assessment.dimension_scores.items():
            current_dim_avg = self.performance_metrics['dimension_averages'][dimension.value]
            new_dim_avg = ((current_dim_avg * (count - 1)) + score.score) / count
            self.performance_metrics['dimension_averages'][dimension.value] = new_dim_avg
        
        # Add to history (keep last 1000)
        self.quality_history.append({
            'timestamp': assessment.timestamp.isoformat(),
            'overall_score': assessment.overall_score,
            'grade': assessment.quality_grade,
            'is_acceptable': assessment.is_acceptable,
            'processing_time_ms': assessment.processing_time_ms
        })
        
        if len(self.quality_history) > 1000:
            self.quality_history = self.quality_history[-1000:]
    
    
    def get_scoring_statistics(self) -> Dict[str, Any]:
        """Get scoring statistics"""
        return {
            'performance_metrics': self.performance_metrics,
            'recent_scores': [h['overall_score'] for h in self.quality_history[-50:]],
            'grade_distribution': {
                grade: count for grade, count in self.performance_metrics['quality_distribution'].items()
            },
            'dimension_performance': self.performance_metrics['dimension_averages'],
            'total_assessments': len(self.quality_history)
        }
