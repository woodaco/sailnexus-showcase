"""Stage-processor mixin for :class:`QualityAssessmentPipeline`.

Implements per-stage workflows for preprocessing, quality scoring, content
validation, duplicate detection, enrichment, pattern analysis, report
generation, and postprocessing.
"""

import asyncio
import logging
from typing import Any, Dict, List

from ..content_validator import ValidationSeverity
from ..duplicate_detector import SimilarityMethod
from ..extraction_quality_scorer import QualityDimension
from .types import PipelineStage

logger = logging.getLogger(__name__)


class StageProcessorsMixin:
    # Stage processors

    async def _process_preprocessing(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Preprocess records for quality assessment"""

        records = data['working_records']

        # Data cleaning and normalization
        cleaned_records = []
        preprocessing_stats = {
            'original_count': len(records),
            'cleaned_count': 0,
            'invalid_records': 0,
            'normalization_changes': 0
        }

        for record in records:
            # Basic validation - ensure record has required structure
            if not isinstance(record, dict):
                preprocessing_stats['invalid_records'] += 1
                continue

            # Normalize field names and values
            normalized_record = await self._normalize_record(record)
            cleaned_records.append(normalized_record)

            if normalized_record != record:
                preprocessing_stats['normalization_changes'] += 1

        preprocessing_stats['cleaned_count'] = len(cleaned_records)

        return {
            'working_records': cleaned_records,
            'preprocessing_stats': preprocessing_stats
        }

    async def _process_quality_scoring(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Process quality scoring for all records"""

        records = data['working_records']
        quality_scores = {}
        individual_scores = []

        # Process records in batches for efficiency
        batch_size = min(self.config.batch_size, len(records))

        for i in range(0, len(records), batch_size):
            batch = records[i:i + batch_size]

            # Process batch
            if self.config.parallel_processing and len(batch) > 1:
                batch_scores = await self._process_quality_batch_parallel(batch)
            else:
                batch_scores = await self._process_quality_batch_sequential(batch)

            individual_scores.extend(batch_scores)

        # Calculate aggregate statistics
        if individual_scores:
            scores = [score.overall_score for score in individual_scores]
            quality_scores = {
                'individual_scores': [
                    {
                        'overall_score': score.overall_score,
                        'quality_grade': score.quality_grade,
                        'dimension_scores': score.dimension_scores,
                        'is_acceptable': score.is_acceptable,
                        'critical_issues': score.critical_issues
                    } for score in individual_scores
                ],
                'average_score': sum(scores) / len(scores),
                'min_score': min(scores),
                'max_score': max(scores),
                'acceptable_count': sum(1 for score in individual_scores if score.is_acceptable),
                'grade_distribution': self._calculate_grade_distribution(individual_scores),
                'dimension_averages': self._calculate_dimension_averages(individual_scores)
            }

        return {
            'quality_scores': quality_scores,
            'quality_summary': quality_scores
        }

    async def _process_content_validation(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Process content validation for all records"""

        records = data['working_records']
        validation_results = []

        # Validate all records
        for record in records:
            validation_result = await self.content_validator.validate_content(record)
            validation_results.append(validation_result)

        # Aggregate validation statistics
        validation_summary = {
            'total_records': len(validation_results),
            'valid_records': sum(1 for result in validation_results if result.is_valid),
            'invalid_records': sum(1 for result in validation_results if not result.is_valid),
            'total_errors': sum(1 for result in validation_results for issue in result.issues if issue.severity in (ValidationSeverity.ERROR, ValidationSeverity.CRITICAL)),
            'total_warnings': sum(1 for result in validation_results for issue in result.issues if issue.severity == ValidationSeverity.WARNING),
            'error_categories': {},
            'most_common_issues': []
        }

        # Analyze error patterns
        all_errors = []
        for result in validation_results:
            all_errors.extend([issue.rule_id for issue in result.issues if issue.severity in (ValidationSeverity.ERROR, ValidationSeverity.CRITICAL)])

        error_frequency = {}
        for error in all_errors:
            error_frequency[error] = error_frequency.get(error, 0) + 1

        validation_summary['most_common_issues'] = sorted(
            error_frequency.items(),
            key=lambda x: x[1],
            reverse=True
        )[:10]

        return {
            'validation_results': validation_results,
            'validation_summary': validation_summary
        }

    async def _process_duplicate_detection(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Process duplicate detection analysis"""

        records = data['working_records']

        # Perform duplicate detection
        duplicate_results = await self.duplicate_detector.detect_duplicates(
            records,
            method=SimilarityMethod.COMPOSITE
        )

        # Advanced pattern analysis if enabled
        pattern_analysis = {}
        if self.config.enable_ml_features and len(records) > 10:
            pattern_analysis = await self.duplicate_detector.detect_similarity_patterns(
                records,
                use_ml_features=True
            )

        # Aggregate duplicate statistics
        duplicate_summary = {
            'total_records': len(records),
            'duplicate_groups': len(duplicate_results.duplicate_groups),
            'total_duplicates': sum(len(group) for group in duplicate_results.duplicate_groups),
            'unique_records': len(records) - sum(len(group) - 1 for group in duplicate_results.duplicate_groups),
            'duplicates_found': duplicate_results.duplicates_found,
            'processing_time_ms': duplicate_results.processing_time_ms
        }

        return {
            'duplicate_analysis': {
                'results': duplicate_results,
                'pattern_analysis': pattern_analysis
            },
            'duplicate_summary': duplicate_summary
        }

    async def _process_data_enrichment(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Process data enrichment if enabled"""

        if not self.config.stages_enabled.get(PipelineStage.DATA_ENRICHMENT, False):
            return {'enrichment_summary': {'enabled': False}}

        records = data['working_records']
        enrichment_results = []

        # Enrich records
        for record in records:
            enriched_record = await self.data_enricher.enrich_boat_data(record)
            enrichment_results.append(enriched_record)

        # Calculate enrichment statistics
        enrichment_summary = {
            'total_records': len(records),
            'enriched_records': len(enrichment_results),
            'enrichment_types': {},
            'quality_improvements': 0
        }

        return {
            'enrichment_results': enrichment_results,
            'enrichment_summary': enrichment_summary
        }

    async def _process_pattern_analysis(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Process advanced pattern analysis"""

        records = data['working_records']

        # Combine analysis from all previous stages
        pattern_analysis = {
            'data_patterns': {},
            'quality_patterns': {},
            'validation_patterns': {},
            'similarity_patterns': {}
        }

        # Analyze quality patterns
        if 'quality_scores' in data:
            quality_scores = data['quality_scores']
            pattern_analysis['quality_patterns'] = await self._analyze_quality_patterns(
                records, quality_scores
            )

        # Analyze validation patterns
        if 'validation_results' in data:
            validation_results = data['validation_results']
            pattern_analysis['validation_patterns'] = await self._analyze_validation_patterns(
                records, validation_results
            )

        # Incorporate duplicate detection patterns
        if 'duplicate_analysis' in data:
            duplicate_analysis = data['duplicate_analysis']
            if 'pattern_analysis' in duplicate_analysis:
                pattern_analysis['similarity_patterns'] = duplicate_analysis['pattern_analysis']

        return {
            'pattern_analysis': pattern_analysis
        }

    async def _process_report_generation(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Generate quality assessment reports"""

        # Compile recommendations from all stages
        recommendations = []

        # Quality-based recommendations
        if 'quality_summary' in data:
            quality_recommendations = await self._generate_quality_recommendations(
                data['quality_summary']
            )
            recommendations.extend(quality_recommendations)

        # Validation-based recommendations
        if 'validation_summary' in data:
            validation_recommendations = await self._generate_validation_recommendations(
                data['validation_summary']
            )
            recommendations.extend(validation_recommendations)

        # Duplicate-based recommendations
        if 'duplicate_summary' in data:
            duplicate_recommendations = await self._generate_duplicate_recommendations(
                data['duplicate_summary']
            )
            recommendations.extend(duplicate_recommendations)

        # Pattern-based recommendations
        if 'pattern_analysis' in data:
            pattern_recommendations = await self._generate_pattern_recommendations(
                data['pattern_analysis']
            )
            recommendations.extend(pattern_recommendations)

        # Sort recommendations by priority
        recommendations.sort(key=lambda x: {
            'critical': 0, 'high': 1, 'medium': 2, 'low': 3, 'info': 4
        }.get(x.get('priority', 'low'), 3))

        return {
            'recommendations': recommendations
        }

    async def _process_postprocessing(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Postprocess results and clean up"""

        # Final data cleanup and organization
        final_data = {}

        # Save intermediate results if configured
        if self.config.save_intermediate_results:
            final_data['intermediate_results'] = {
                stage.value: data.get(f'{stage.value}_results', {})
                for stage in PipelineStage
            }

        # Performance metrics
        final_data['performance_metrics'] = {
            'pipeline_mode': self.config.mode.value,
            'stages_executed': len([s for s, enabled in self.config.stages_enabled.items() if enabled]),
            'total_processing_time': sum(
                stage_result.get('processing_time_ms', 0)
                for stage_result in data.get('stage_results', {}).values()
            )
        }

        return final_data

    # Helper methods

    async def _normalize_record(self, record: Dict[str, Any]) -> Dict[str, Any]:
        """Normalize record field names and values"""

        normalized = {}

        # Field name normalization mapping
        field_mappings = {
            'boat_name': 'title',
            'boat_title': 'title',
            'listing_title': 'title',
            'boat_price': 'price',
            'asking_price': 'price',
            'list_price': 'price',
            'boat_year': 'year',
            'model_year': 'year',
            'year_built': 'year',
            'boat_length': 'length',
            'overall_length': 'length',
            'loa': 'length',
            'boat_beam': 'beam',
            'boat_draft': 'draft',
            'boat_make': 'make',
            'manufacturer': 'make',
            'boat_model': 'model',
            'boat_type': 'type',
            'vessel_type': 'type',
            'boat_condition': 'condition',
            'vessel_condition': 'condition'
        }

        for key, value in record.items():
            # Normalize field name
            normalized_key = field_mappings.get(key.lower(), key.lower())

            # Normalize value
            if isinstance(value, str):
                value = value.strip()
                if value.lower() in ['', 'n/a', 'null', 'none', 'unknown']:
                    value = None

            normalized[normalized_key] = value

        return normalized

    async def _process_quality_batch_parallel(self, batch: List[Dict[str, Any]]):
        """Process quality scoring batch in parallel"""

        tasks = []
        for record in batch:
            if self.config.enable_ml_features:
                task = self.quality_scorer.calculate_ml_quality_score(record)
            else:
                task = self.quality_scorer.calculate_quality_score(record)
            tasks.append(task)

        # Limit concurrent tasks
        semaphore = asyncio.Semaphore(self.config.max_concurrent_workers)

        async def limited_task(task):
            async with semaphore:
                return await task

        limited_tasks = [limited_task(task) for task in tasks]
        return await asyncio.gather(*limited_tasks)

    async def _process_quality_batch_sequential(self, batch: List[Dict[str, Any]]):
        """Process quality scoring batch sequentially"""

        results = []
        for record in batch:
            if self.config.enable_ml_features:
                result = await self.quality_scorer.calculate_ml_quality_score(record)
            else:
                result = await self.quality_scorer.calculate_quality_score(record)
            results.append(result)

        return results

    def _calculate_grade_distribution(self, scores):
        """Calculate distribution of quality grades"""

        distribution = {'A': 0, 'B': 0, 'C': 0, 'D': 0, 'F': 0}

        for score in scores:
            grade = score.quality_grade
            if grade in distribution:
                distribution[grade] += 1

        return distribution

    def _calculate_dimension_averages(self, scores):
        """Calculate average scores for each quality dimension"""

        dimension_totals = {}
        dimension_counts = {}

        for score in scores:
            for dimension, value in score.dimension_scores.items():
                if dimension not in dimension_totals:
                    dimension_totals[dimension] = 0
                    dimension_counts[dimension] = 0

                dimension_totals[dimension] += value
                dimension_counts[dimension] += 1

        averages = {}
        for dimension in dimension_totals:
            if dimension_counts[dimension] > 0:
                averages[dimension] = dimension_totals[dimension] / dimension_counts[dimension]

        return averages

    async def _analyze_quality_patterns(self, records, quality_scores):
        """Analyze patterns in quality scores"""

        patterns = {}

        if 'individual_scores' in quality_scores:
            scores = quality_scores['individual_scores']

            # Score distribution analysis
            score_values = [score['overall_score'] for score in scores]
            patterns['score_distribution'] = {
                'mean': sum(score_values) / len(score_values) if score_values else 0,
                'median': sorted(score_values)[len(score_values) // 2] if score_values else 0,
                'low_quality_count': sum(1 for score in score_values if score < 60),
                'high_quality_count': sum(1 for score in score_values if score >= 90)
            }

            # Dimension analysis
            dimension_patterns = {}
            for dimension in QualityDimension:
                dimension_scores = []
                for score in scores:
                    if dimension.value in score.get('dimension_scores', {}):
                        dimension_scores.append(score['dimension_scores'][dimension.value])

                if dimension_scores:
                    dimension_patterns[dimension.value] = {
                        'average': sum(dimension_scores) / len(dimension_scores),
                        'lowest_performers': sum(1 for s in dimension_scores if s < 50)
                    }

            patterns['dimension_patterns'] = dimension_patterns

        return patterns

    async def _analyze_validation_patterns(self, records, validation_results):
        """Analyze patterns in validation results"""

        patterns = {}

        # Error frequency analysis
        error_frequency = {}
        for result in validation_results:
            for error in result.errors:
                rule_id = error.rule_id
                error_frequency[rule_id] = error_frequency.get(rule_id, 0) + 1

        patterns['error_frequency'] = dict(sorted(
            error_frequency.items(),
            key=lambda x: x[1],
            reverse=True
        )[:10])

        # Severity distribution
        severity_counts = {}
        for result in validation_results:
            for error in result.errors:
                severity = error.severity.value
                severity_counts[severity] = severity_counts.get(severity, 0) + 1

        patterns['severity_distribution'] = severity_counts

        return patterns
