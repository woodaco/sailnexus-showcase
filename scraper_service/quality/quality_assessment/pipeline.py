"""
Quality Assessment Pipeline Orchestrator

This module orchestrates quality assessment workflows, coordinating
quality scoring, validation, duplicate detection, and data enrichment processes.
"""

import logging
import time
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

from ..content_validator import ContentValidator
from ..duplicate_detector import DuplicateDetector
from ..extraction_quality_scorer import ExtractionQualityScorer
from ..spec_normalization import DataEnrichmentPipeline
from .recommendations import RecommendationsMixin
from .stages import StageProcessorsMixin
from .types import (
    PipelineConfig,
    PipelineMode,
    PipelineResult,
    PipelineStage,
    StageResult,
)

logger = logging.getLogger(__name__)


class QualityAssessmentPipeline(StageProcessorsMixin, RecommendationsMixin):
    """Orchestrates quality assessment workflows"""

    def __init__(self, config: Optional[PipelineConfig] = None):
        self.config = config or PipelineConfig()

        # Initialize quality assessment components
        self.quality_scorer = ExtractionQualityScorer()
        self.content_validator = ContentValidator()
        self.duplicate_detector = DuplicateDetector()
        self.data_enricher = DataEnrichmentPipeline()

        # Pipeline state
        self.pipeline_stats = {
            'total_runs': 0,
            'successful_runs': 0,
            'failed_runs': 0,
            'total_records_processed': 0,
            'avg_processing_time_ms': 0.0,
            'last_run_timestamp': None
        }

        # Stage processors
        self.stage_processors = {
            PipelineStage.PREPROCESSING: self._process_preprocessing,
            PipelineStage.QUALITY_SCORING: self._process_quality_scoring,
            PipelineStage.CONTENT_VALIDATION: self._process_content_validation,
            PipelineStage.DUPLICATE_DETECTION: self._process_duplicate_detection,
            PipelineStage.DATA_ENRICHMENT: self._process_data_enrichment,
            PipelineStage.PATTERN_ANALYSIS: self._process_pattern_analysis,
            PipelineStage.REPORT_GENERATION: self._process_report_generation,
            PipelineStage.POSTPROCESSING: self._process_postprocessing
        }

    async def assess_quality(
        self,
        records: List[Dict[str, Any]],
        metadata: Optional[Dict[str, Any]] = None
    ) -> PipelineResult:
        """Run quality assessment pipeline"""

        start_time = time.time()

        try:
            logger.info(f"Starting quality assessment pipeline for {len(records)} records")

            # Initialize result
            result = PipelineResult(
                records_processed=len(records),
                metadata=metadata or {}
            )

            # Prepare data for processing
            processed_data = {
                'original_records': records,
                'working_records': records.copy(),
                'quality_scores': {},
                'validation_results': {},
                'duplicate_analysis': {},
                'enrichment_results': {},
                'pattern_analysis': {},
                'recommendations': []
            }

            # Execute pipeline stages
            enabled_stages = [stage for stage, enabled in self.config.stages_enabled.items() if enabled]

            for stage in enabled_stages:
                stage_result = await self._execute_stage(stage, processed_data)
                result.stage_results[stage] = stage_result.data

                if not stage_result.success:
                    result.errors.extend(stage_result.errors)
                    logger.error(f"Stage {stage.value} failed: {stage_result.errors}")

                result.warnings.extend(stage_result.warnings)

                # Update processed data with stage results
                if stage_result.data:
                    processed_data.update(stage_result.data)

            # Compile final results
            result.quality_summary = processed_data.get('quality_summary', {})
            result.validation_summary = processed_data.get('validation_summary', {})
            result.duplicate_summary = processed_data.get('duplicate_summary', {})
            result.enrichment_summary = processed_data.get('enrichment_summary', {})
            result.pattern_analysis = processed_data.get('pattern_analysis', {})
            result.recommendations = processed_data.get('recommendations', [])

            # Update pipeline statistics
            processing_time = (time.time() - start_time) * 1000
            result.processing_time_ms = processing_time

            self._update_pipeline_stats(True, len(records), processing_time)

            logger.info(f"Quality assessment pipeline completed in {processing_time:.1f}ms")

            return result

        except Exception as e:
            processing_time = (time.time() - start_time) * 1000
            logger.error(f"Quality assessment pipeline failed: {e}")

            self._update_pipeline_stats(False, len(records), processing_time)

            return PipelineResult(
                records_processed=len(records),
                processing_time_ms=processing_time,
                errors=[f"Pipeline execution failed: {str(e)}"],
                metadata=metadata or {}
            )

    async def assess_single_record(
        self,
        record: Dict[str, Any],
        metadata: Optional[Dict[str, Any]] = None
    ) -> Dict[str, Any]:
        """Assess quality of a single record (optimized for real-time processing)"""

        start_time = time.time()

        try:
            # Use fast mode for single record assessment
            original_mode = self.config.mode
            self.config.mode = PipelineMode.REAL_TIME

            result = await self.assess_quality([record], metadata)

            # Restore original mode
            self.config.mode = original_mode

            # Extract single record results
            if result.quality_summary and 'individual_scores' in result.quality_summary:
                individual_scores = result.quality_summary['individual_scores']
                if individual_scores:
                    return individual_scores[0]

            # Fallback to basic quality assessment
            quality_score = await self.quality_scorer.calculate_quality_score(record, metadata)
            validation_result = await self.content_validator.validate_content(record)

            return {
                'overall_score': quality_score.overall_score,
                'quality_grade': quality_score.quality_grade,
                'dimension_scores': quality_score.dimension_scores,
                'validation_passed': validation_result.is_valid,
                'critical_issues': quality_score.critical_issues,
                'processing_time_ms': (time.time() - start_time) * 1000
            }

        except Exception as e:
            logger.error(f"Single record quality assessment failed: {e}")
            return {
                'overall_score': 0.0,
                'quality_grade': 'F',
                'validation_passed': False,
                'critical_issues': [f"Assessment failed: {str(e)}"],
                'processing_time_ms': (time.time() - start_time) * 1000
            }

    async def _execute_stage(
        self,
        stage: PipelineStage,
        data: Dict[str, Any]
    ) -> StageResult:
        """Execute individual pipeline stage"""

        start_time = time.time()

        try:
            logger.debug(f"Executing pipeline stage: {stage.value}")

            processor = self.stage_processors.get(stage)
            if not processor:
                return StageResult(
                    stage=stage,
                    success=False,
                    processing_time_ms=0,
                    records_processed=0,
                    errors=[f"No processor found for stage {stage.value}"]
                )

            # Execute stage processor
            stage_data = await processor(data)

            processing_time = (time.time() - start_time) * 1000

            return StageResult(
                stage=stage,
                success=True,
                processing_time_ms=processing_time,
                records_processed=len(data.get('working_records', [])),
                data=stage_data
            )

        except Exception as e:
            processing_time = (time.time() - start_time) * 1000
            logger.error(f"Stage {stage.value} execution failed: {e}")

            return StageResult(
                stage=stage,
                success=False,
                processing_time_ms=processing_time,
                records_processed=0,
                errors=[f"Stage execution failed: {str(e)}"]
            )

    def _update_pipeline_stats(self, success: bool, record_count: int, processing_time: float):
        """Update pipeline execution statistics"""

        self.pipeline_stats['total_runs'] += 1

        if success:
            self.pipeline_stats['successful_runs'] += 1
        else:
            self.pipeline_stats['failed_runs'] += 1

        self.pipeline_stats['total_records_processed'] += record_count

        # Update average processing time
        total_time = (self.pipeline_stats['avg_processing_time_ms'] *
                     (self.pipeline_stats['total_runs'] - 1) + processing_time)
        self.pipeline_stats['avg_processing_time_ms'] = total_time / self.pipeline_stats['total_runs']

        self.pipeline_stats['last_run_timestamp'] = datetime.now(timezone.utc)

    def get_pipeline_statistics(self) -> Dict[str, Any]:
        """Get current pipeline execution statistics"""
        return self.pipeline_stats.copy()

    def reset_statistics(self):
        """Reset pipeline statistics"""
        self.pipeline_stats = {
            'total_runs': 0,
            'successful_runs': 0,
            'failed_runs': 0,
            'total_records_processed': 0,
            'avg_processing_time_ms': 0.0,
            'last_run_timestamp': None
        }
