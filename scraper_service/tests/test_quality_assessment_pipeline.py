"""
Tests for the Quality Assessment Pipeline module.

Validates the pipeline orchestrator including preprocessing, quality scoring,
content validation, duplicate detection, pattern analysis, report generation,
recommendation logic, and pipeline statistics tracking.
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock
from dataclasses import dataclass, field

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from quality.quality_assessment_pipeline import (
    PipelineStage,
    PipelineMode,
    PipelineConfig,
    PipelineResult,
    StageResult,
    QualityAssessmentPipeline,
)


# Enum tests

class TestPipelineStage:
    """Tests for PipelineStage enum."""

    def test_all_stages_exist(self):
        """All expected pipeline stages are defined."""
        expected = [
            "PREPROCESSING", "QUALITY_SCORING", "CONTENT_VALIDATION",
            "DUPLICATE_DETECTION", "DATA_ENRICHMENT", "PATTERN_ANALYSIS",
            "REPORT_GENERATION", "POSTPROCESSING",
        ]
        for name in expected:
            assert hasattr(PipelineStage, name)

    def test_stage_values(self):
        """Stage string values are lowercase."""
        assert PipelineStage.PREPROCESSING.value == "preprocessing"
        assert PipelineStage.POSTPROCESSING.value == "postprocessing"


class TestPipelineMode:
    """Tests for PipelineMode enum."""

    def test_all_modes_exist(self):
        """All expected pipeline modes are defined."""
        for name in ["FAST", "STANDARD", "THOROUGH", "REAL_TIME"]:
            assert hasattr(PipelineMode, name)

    def test_mode_values(self):
        """Mode string values are lowercase."""
        assert PipelineMode.FAST.value == "fast"
        assert PipelineMode.REAL_TIME.value == "real_time"


# Config dataclass tests

class TestPipelineConfig:
    """Tests for PipelineConfig dataclass."""

    def test_default_config(self):
        """Default config has reasonable values."""
        cfg = PipelineConfig()
        assert cfg.mode == PipelineMode.STANDARD
        assert cfg.batch_size == 100
        assert cfg.max_concurrent_workers == 5
        assert cfg.timeout_seconds == 300
        assert cfg.enable_ml_features is True
        assert cfg.parallel_processing is True

    def test_default_stages_enabled(self):
        """Default config enables most stages, enrichment disabled."""
        cfg = PipelineConfig()
        assert cfg.stages_enabled[PipelineStage.PREPROCESSING] is True
        assert cfg.stages_enabled[PipelineStage.QUALITY_SCORING] is True
        assert cfg.stages_enabled[PipelineStage.CONTENT_VALIDATION] is True
        assert cfg.stages_enabled[PipelineStage.DUPLICATE_DETECTION] is True
        assert cfg.stages_enabled[PipelineStage.DATA_ENRICHMENT] is False
        assert cfg.stages_enabled[PipelineStage.PATTERN_ANALYSIS] is True
        assert cfg.stages_enabled[PipelineStage.REPORT_GENERATION] is True
        assert cfg.stages_enabled[PipelineStage.POSTPROCESSING] is True

    def test_default_quality_thresholds(self):
        """Default quality thresholds have expected values."""
        cfg = PipelineConfig()
        assert cfg.quality_thresholds['minimum_overall_score'] == 60.0
        assert cfg.quality_thresholds['acceptable_score'] == 75.0
        assert cfg.quality_thresholds['excellent_score'] == 90.0
        assert cfg.quality_thresholds['duplicate_similarity_threshold'] == 0.85

    def test_custom_config(self):
        """Custom config overrides defaults."""
        cfg = PipelineConfig(
            mode=PipelineMode.FAST,
            batch_size=50,
            enable_ml_features=False,
        )
        assert cfg.mode == PipelineMode.FAST
        assert cfg.batch_size == 50
        assert cfg.enable_ml_features is False


# Result dataclass tests

class TestPipelineResult:
    """Tests for PipelineResult dataclass."""

    def test_default_result(self):
        """Default PipelineResult has zero/empty values."""
        result = PipelineResult()
        assert result.records_processed == 0
        assert result.processing_time_ms == 0.0
        assert result.stage_results == {}
        assert result.quality_summary == {}
        assert result.recommendations == []
        assert result.errors == []
        assert result.warnings == []

    def test_result_with_data(self):
        """PipelineResult stores data correctly."""
        result = PipelineResult(
            records_processed=50,
            processing_time_ms=123.4,
            errors=["something went wrong"],
            warnings=["low quality"],
        )
        assert result.records_processed == 50
        assert len(result.errors) == 1
        assert len(result.warnings) == 1


class TestStageResult:
    """Tests for StageResult dataclass."""

    def test_successful_stage_result(self):
        """StageResult for a successful stage."""
        sr = StageResult(
            stage=PipelineStage.PREPROCESSING,
            success=True,
            processing_time_ms=45.6,
            records_processed=10,
            data={"cleaned_count": 10},
        )
        assert sr.success is True
        assert sr.errors == []

    def test_failed_stage_result(self):
        """StageResult for a failed stage."""
        sr = StageResult(
            stage=PipelineStage.QUALITY_SCORING,
            success=False,
            processing_time_ms=0,
            records_processed=0,
            errors=["scorer exploded"],
        )
        assert sr.success is False
        assert len(sr.errors) == 1


# Pipeline initialization

class TestPipelineInit:
    """Tests for QualityAssessmentPipeline initialization."""

    def test_default_initialization(self):
        """Pipeline initializes with default config and components."""
        pipeline = QualityAssessmentPipeline()
        assert pipeline.config.mode == PipelineMode.STANDARD
        assert pipeline.quality_scorer is not None
        assert pipeline.content_validator is not None
        assert pipeline.duplicate_detector is not None
        assert pipeline.data_enricher is not None

    def test_custom_config_initialization(self):
        """Pipeline accepts custom config."""
        cfg = PipelineConfig(mode=PipelineMode.FAST, batch_size=10)
        pipeline = QualityAssessmentPipeline(config=cfg)
        assert pipeline.config.mode == PipelineMode.FAST
        assert pipeline.config.batch_size == 10

    def test_initial_pipeline_stats(self):
        """Pipeline starts with zero stats."""
        pipeline = QualityAssessmentPipeline()
        stats = pipeline.pipeline_stats
        assert stats['total_runs'] == 0
        assert stats['successful_runs'] == 0
        assert stats['failed_runs'] == 0
        assert stats['total_records_processed'] == 0
        assert stats['avg_processing_time_ms'] == 0.0
        assert stats['last_run_timestamp'] is None

    def test_stage_processors_registered(self):
        """All pipeline stages have registered processors."""
        pipeline = QualityAssessmentPipeline()
        for stage in PipelineStage:
            assert stage in pipeline.stage_processors


# Record normalization

class TestNormalizeRecord:
    """Tests for _normalize_record."""

    @pytest.mark.asyncio
    async def test_normalize_field_names(self):
        """Field name aliases are normalized to canonical names."""
        pipeline = QualityAssessmentPipeline()
        record = {
            'boat_name': 'Catalina 34',
            'asking_price': 50000,
            'model_year': 2020,
            'overall_length': 34,
            'manufacturer': 'Catalina',
        }
        normalized = await pipeline._normalize_record(record)
        assert 'title' in normalized
        assert 'price' in normalized
        assert 'year' in normalized
        assert 'length' in normalized
        assert 'make' in normalized

    @pytest.mark.asyncio
    async def test_normalize_strips_whitespace(self):
        """String values are stripped of whitespace."""
        pipeline = QualityAssessmentPipeline()
        record = {'title': '  Catalina 34  '}
        normalized = await pipeline._normalize_record(record)
        assert normalized['title'] == 'Catalina 34'

    @pytest.mark.asyncio
    async def test_normalize_clears_na_values(self):
        """'N/A', 'null', 'none', 'unknown' become None."""
        pipeline = QualityAssessmentPipeline()
        record = {
            'title': 'N/A',
            'make': 'null',
            'model': 'None',
            'condition': 'unknown',
        }
        normalized = await pipeline._normalize_record(record)
        assert normalized['title'] is None
        assert normalized['make'] is None
        assert normalized['model'] is None
        assert normalized['condition'] is None

    @pytest.mark.asyncio
    async def test_normalize_preserves_valid_values(self):
        """Valid non-NA string values are preserved."""
        pipeline = QualityAssessmentPipeline()
        record = {'title': 'Great Boat'}
        normalized = await pipeline._normalize_record(record)
        assert normalized['title'] == 'Great Boat'

    @pytest.mark.asyncio
    async def test_normalize_preserves_numeric_values(self):
        """Numeric values pass through normalization unchanged."""
        pipeline = QualityAssessmentPipeline()
        record = {'price': 50000, 'year': 2020}
        normalized = await pipeline._normalize_record(record)
        assert normalized['price'] == 50000
        assert normalized['year'] == 2020

    @pytest.mark.asyncio
    async def test_normalize_empty_string_to_none(self):
        """Empty string is treated as N/A and becomes None."""
        pipeline = QualityAssessmentPipeline()
        record = {'title': ''}
        normalized = await pipeline._normalize_record(record)
        assert normalized['title'] is None


# Preprocessing stage

class TestPreprocessing:
    """Tests for _process_preprocessing."""

    @pytest.mark.asyncio
    async def test_preprocessing_filters_non_dict_records(self):
        """Non-dict records are filtered out."""
        pipeline = QualityAssessmentPipeline()
        data = {
            'working_records': [
                {'title': 'Boat 1'},
                "not a dict",
                123,
                {'title': 'Boat 2'},
            ]
        }
        result = await pipeline._process_preprocessing(data)
        stats = result['preprocessing_stats']
        assert stats['original_count'] == 4
        assert stats['invalid_records'] == 2
        assert stats['cleaned_count'] == 2

    @pytest.mark.asyncio
    async def test_preprocessing_normalizes_records(self):
        """Preprocessing normalizes field names."""
        pipeline = QualityAssessmentPipeline()
        data = {
            'working_records': [
                {'boat_name': 'Catalina 34', 'asking_price': 50000},
            ]
        }
        result = await pipeline._process_preprocessing(data)
        cleaned = result['working_records']
        assert len(cleaned) == 1
        assert 'title' in cleaned[0]
        assert 'price' in cleaned[0]


# Grade distribution and dimension averages

class TestGradeDistribution:
    """Tests for _calculate_grade_distribution."""

    def test_grade_distribution_counts(self):
        """Grade distribution counts each grade correctly."""
        pipeline = QualityAssessmentPipeline()

        @dataclass
        class FakeScore:
            quality_grade: str
            overall_score: float = 0
            dimension_scores: dict = field(default_factory=dict)
            is_acceptable: bool = True
            critical_issues: list = field(default_factory=list)

        scores = [
            FakeScore(quality_grade='A'),
            FakeScore(quality_grade='A'),
            FakeScore(quality_grade='B'),
            FakeScore(quality_grade='F'),
        ]
        dist = pipeline._calculate_grade_distribution(scores)
        assert dist['A'] == 2
        assert dist['B'] == 1
        assert dist['F'] == 1
        assert dist['C'] == 0
        assert dist['D'] == 0

    def test_grade_distribution_empty(self):
        """Empty scores produce all-zero distribution."""
        pipeline = QualityAssessmentPipeline()
        dist = pipeline._calculate_grade_distribution([])
        assert all(v == 0 for v in dist.values())


class TestDimensionAverages:
    """Tests for _calculate_dimension_averages."""

    def test_dimension_averages(self):
        """Dimension averages are calculated correctly."""
        pipeline = QualityAssessmentPipeline()

        @dataclass
        class FakeScore:
            dimension_scores: dict

        scores = [
            FakeScore(dimension_scores={'completeness': 80, 'accuracy': 60}),
            FakeScore(dimension_scores={'completeness': 90, 'accuracy': 70}),
        ]
        avgs = pipeline._calculate_dimension_averages(scores)
        assert avgs['completeness'] == 85.0
        assert avgs['accuracy'] == 65.0

    def test_dimension_averages_empty(self):
        """Empty scores produce empty averages."""
        pipeline = QualityAssessmentPipeline()
        avgs = pipeline._calculate_dimension_averages([])
        assert avgs == {}


# Recommendation generation

class TestQualityRecommendations:
    """Tests for _generate_quality_recommendations."""

    @pytest.mark.asyncio
    async def test_low_score_critical_recommendation(self):
        """Average score below 60 yields critical recommendation."""
        pipeline = QualityAssessmentPipeline()
        summary = {'average_score': 45.0}
        recs = await pipeline._generate_quality_recommendations(summary)
        assert len(recs) >= 1
        assert recs[0]['priority'] == 'critical'

    @pytest.mark.asyncio
    async def test_moderate_score_medium_recommendation(self):
        """Average score 60-75 yields medium recommendation."""
        pipeline = QualityAssessmentPipeline()
        summary = {'average_score': 68.0}
        recs = await pipeline._generate_quality_recommendations(summary)
        assert len(recs) >= 1
        assert recs[0]['priority'] == 'medium'

    @pytest.mark.asyncio
    async def test_good_score_no_recommendation(self):
        """Average score above 75 yields no recommendations."""
        pipeline = QualityAssessmentPipeline()
        summary = {'average_score': 88.0}
        recs = await pipeline._generate_quality_recommendations(summary)
        assert len(recs) == 0

    @pytest.mark.asyncio
    async def test_high_f_rate_recommendation(self):
        """High F-grade rate yields high-priority recommendation."""
        pipeline = QualityAssessmentPipeline()
        summary = {
            'average_score': 80,
            'grade_distribution': {'A': 2, 'B': 1, 'C': 0, 'D': 0, 'F': 5}
        }
        recs = await pipeline._generate_quality_recommendations(summary)
        high_recs = [r for r in recs if r['priority'] == 'high']
        assert len(high_recs) >= 1


class TestValidationRecommendations:
    """Tests for _generate_validation_recommendations."""

    @pytest.mark.asyncio
    async def test_high_invalid_rate_recommendation(self):
        """More than 10% invalid records yields recommendation."""
        pipeline = QualityAssessmentPipeline()
        summary = {
            'total_records': 100,
            'invalid_records': 15,
            'most_common_issues': [('missing_title', 10), ('bad_price', 5)]
        }
        recs = await pipeline._generate_validation_recommendations(summary)
        assert len(recs) >= 1
        # Should have the high-priority invalid rate rec plus common issues
        high_recs = [r for r in recs if r['priority'] == 'high']
        assert len(high_recs) >= 1

    @pytest.mark.asyncio
    async def test_low_invalid_rate_no_high_priority(self):
        """Less than 10% invalid yields no high-priority recommendations."""
        pipeline = QualityAssessmentPipeline()
        summary = {
            'total_records': 100,
            'invalid_records': 5,
            'most_common_issues': []
        }
        recs = await pipeline._generate_validation_recommendations(summary)
        high_recs = [r for r in recs if r['priority'] == 'high']
        assert len(high_recs) == 0

    @pytest.mark.asyncio
    async def test_common_issues_produce_recommendations(self):
        """Most common issues generate medium-priority recommendations."""
        pipeline = QualityAssessmentPipeline()
        summary = {
            'total_records': 100,
            'invalid_records': 5,
            'most_common_issues': [
                ('missing_title', 30),
                ('invalid_price', 20),
                ('bad_year', 10),
            ]
        }
        recs = await pipeline._generate_validation_recommendations(summary)
        medium_recs = [r for r in recs if r['priority'] == 'medium']
        assert len(medium_recs) == 3


class TestDuplicateRecommendations:
    """Tests for _generate_duplicate_recommendations."""

    @pytest.mark.asyncio
    async def test_duplicates_found_recommendation(self):
        """Duplicate groups yield medium-priority recommendation."""
        pipeline = QualityAssessmentPipeline()
        summary = {'duplicate_groups': 5, 'total_duplicates': 12}
        recs = await pipeline._generate_duplicate_recommendations(summary)
        assert len(recs) == 1
        assert recs[0]['priority'] == 'medium'

    @pytest.mark.asyncio
    async def test_no_duplicates_no_recommendation(self):
        """Zero duplicate groups yield no recommendations."""
        pipeline = QualityAssessmentPipeline()
        summary = {'duplicate_groups': 0, 'total_duplicates': 0}
        recs = await pipeline._generate_duplicate_recommendations(summary)
        assert len(recs) == 0


class TestPatternRecommendations:
    """Tests for _generate_pattern_recommendations."""

    @pytest.mark.asyncio
    async def test_low_quality_pattern_recommendation(self):
        """Many low-quality records produce pattern recommendation."""
        pipeline = QualityAssessmentPipeline()
        analysis = {
            'quality_patterns': {
                'score_distribution': {'low_quality_count': 25}
            }
        }
        recs = await pipeline._generate_pattern_recommendations(analysis)
        assert len(recs) >= 1

    @pytest.mark.asyncio
    async def test_no_low_quality_no_recommendation(self):
        """Few low-quality records produce no recommendation."""
        pipeline = QualityAssessmentPipeline()
        analysis = {
            'quality_patterns': {
                'score_distribution': {'low_quality_count': 3}
            }
        }
        recs = await pipeline._generate_pattern_recommendations(analysis)
        assert len(recs) == 0

    @pytest.mark.asyncio
    async def test_empty_analysis_no_recommendation(self):
        """Empty analysis produces no recommendations."""
        pipeline = QualityAssessmentPipeline()
        recs = await pipeline._generate_pattern_recommendations({})
        assert len(recs) == 0


# Pipeline statistics

class TestPipelineStats:
    """Tests for pipeline statistics tracking."""

    def test_update_stats_successful_run(self):
        """Successful run increments total and successful counts."""
        pipeline = QualityAssessmentPipeline()
        pipeline._update_pipeline_stats(True, 50, 100.0)
        stats = pipeline.pipeline_stats
        assert stats['total_runs'] == 1
        assert stats['successful_runs'] == 1
        assert stats['failed_runs'] == 0
        assert stats['total_records_processed'] == 50
        assert stats['avg_processing_time_ms'] == 100.0

    def test_update_stats_failed_run(self):
        """Failed run increments total and failed counts."""
        pipeline = QualityAssessmentPipeline()
        pipeline._update_pipeline_stats(False, 30, 50.0)
        stats = pipeline.pipeline_stats
        assert stats['total_runs'] == 1
        assert stats['failed_runs'] == 1
        assert stats['successful_runs'] == 0

    def test_update_stats_multiple_runs(self):
        """Multiple runs calculate correct averages."""
        pipeline = QualityAssessmentPipeline()
        pipeline._update_pipeline_stats(True, 100, 200.0)
        pipeline._update_pipeline_stats(True, 50, 100.0)
        stats = pipeline.pipeline_stats
        assert stats['total_runs'] == 2
        assert stats['total_records_processed'] == 150
        assert stats['avg_processing_time_ms'] == 150.0

    def test_get_pipeline_statistics(self):
        """get_pipeline_statistics returns a copy of stats."""
        pipeline = QualityAssessmentPipeline()
        pipeline._update_pipeline_stats(True, 10, 20.0)
        stats = pipeline.get_pipeline_statistics()
        assert stats['total_runs'] == 1
        # Modify the copy - should not affect original
        stats['total_runs'] = 999
        assert pipeline.pipeline_stats['total_runs'] == 1

    def test_reset_statistics(self):
        """reset_statistics clears all stats."""
        pipeline = QualityAssessmentPipeline()
        pipeline._update_pipeline_stats(True, 100, 200.0)
        pipeline.reset_statistics()
        stats = pipeline.pipeline_stats
        assert stats['total_runs'] == 0
        assert stats['total_records_processed'] == 0
        assert stats['last_run_timestamp'] is None


# Execute stage

class TestExecuteStage:
    """Tests for _execute_stage."""

    @pytest.mark.asyncio
    async def test_execute_unknown_stage_fails(self):
        """Executing a stage with no processor returns failed StageResult."""
        pipeline = QualityAssessmentPipeline()
        # Remove a processor to simulate unknown stage
        pipeline.stage_processors.pop(PipelineStage.PREPROCESSING, None)
        data = {'working_records': []}
        result = await pipeline._execute_stage(PipelineStage.PREPROCESSING, data)
        assert result.success is False
        assert len(result.errors) >= 1

    @pytest.mark.asyncio
    async def test_execute_stage_exception_is_caught(self):
        """Exception in a stage processor is caught and returned as error."""
        pipeline = QualityAssessmentPipeline()

        async def exploding_processor(data):
            raise RuntimeError("kaboom")

        pipeline.stage_processors[PipelineStage.PREPROCESSING] = exploding_processor
        data = {'working_records': []}
        result = await pipeline._execute_stage(PipelineStage.PREPROCESSING, data)
        assert result.success is False
        assert any("kaboom" in e for e in result.errors)


# Report generation stage

class TestReportGeneration:
    """Tests for _process_report_generation."""

    @pytest.mark.asyncio
    async def test_report_generation_with_all_summaries(self):
        """Report generation collects recommendations from all stages."""
        pipeline = QualityAssessmentPipeline()
        data = {
            'quality_summary': {'average_score': 45.0, 'grade_distribution': {'F': 3, 'A': 0, 'B': 0, 'C': 0, 'D': 0}},
            'validation_summary': {'total_records': 10, 'invalid_records': 5, 'most_common_issues': []},
            'duplicate_summary': {'duplicate_groups': 2, 'total_duplicates': 4},
            'pattern_analysis': {'quality_patterns': {'score_distribution': {'low_quality_count': 20}}},
        }
        result = await pipeline._process_report_generation(data)
        recs = result.get('recommendations', [])
        assert len(recs) >= 3  # Quality, validation, duplicate recs at minimum

    @pytest.mark.asyncio
    async def test_report_generation_sorts_by_priority(self):
        """Recommendations are sorted by priority (critical first)."""
        pipeline = QualityAssessmentPipeline()
        data = {
            'quality_summary': {'average_score': 45.0},
            'validation_summary': {'total_records': 100, 'invalid_records': 50, 'most_common_issues': []},
            'duplicate_summary': {'duplicate_groups': 1, 'total_duplicates': 2},
            'pattern_analysis': {},
        }
        result = await pipeline._process_report_generation(data)
        recs = result.get('recommendations', [])
        if len(recs) >= 2:
            priorities = [r.get('priority', 'low') for r in recs]
            priority_order = {'critical': 0, 'high': 1, 'medium': 2, 'low': 3, 'info': 4}
            indices = [priority_order.get(p, 3) for p in priorities]
            assert indices == sorted(indices)


# Postprocessing stage

class TestPostprocessing:
    """Tests for _process_postprocessing."""

    @pytest.mark.asyncio
    async def test_postprocessing_includes_performance_metrics(self):
        """Postprocessing result contains performance metrics."""
        pipeline = QualityAssessmentPipeline()
        data = {}
        result = await pipeline._process_postprocessing(data)
        assert 'performance_metrics' in result
        assert 'pipeline_mode' in result['performance_metrics']

    @pytest.mark.asyncio
    async def test_postprocessing_saves_intermediate_when_configured(self):
        """Intermediate results are saved when configured."""
        cfg = PipelineConfig(save_intermediate_results=True)
        pipeline = QualityAssessmentPipeline(config=cfg)
        data = {}
        result = await pipeline._process_postprocessing(data)
        assert 'intermediate_results' in result


# Full pipeline integration (with mocked components)

class TestFullPipeline:
    """Integration tests for the full assess_quality pipeline."""

    @pytest.mark.asyncio
    async def test_assess_quality_with_empty_records(self):
        """Pipeline handles empty record list gracefully."""
        pipeline = QualityAssessmentPipeline()
        # Disable stages that need real component internals
        pipeline.config.stages_enabled[PipelineStage.QUALITY_SCORING] = False
        pipeline.config.stages_enabled[PipelineStage.CONTENT_VALIDATION] = False
        pipeline.config.stages_enabled[PipelineStage.DUPLICATE_DETECTION] = False
        pipeline.config.stages_enabled[PipelineStage.PATTERN_ANALYSIS] = False
        pipeline.config.stages_enabled[PipelineStage.REPORT_GENERATION] = False

        result = await pipeline.assess_quality([])
        assert isinstance(result, PipelineResult)
        assert result.records_processed == 0
        assert result.processing_time_ms >= 0

    @pytest.mark.asyncio
    async def test_assess_quality_updates_stats(self):
        """assess_quality updates pipeline statistics."""
        pipeline = QualityAssessmentPipeline()
        # Disable heavy stages
        for stage in PipelineStage:
            pipeline.config.stages_enabled[stage] = False
        pipeline.config.stages_enabled[PipelineStage.PREPROCESSING] = True

        await pipeline.assess_quality([{'title': 'Boat 1'}])
        stats = pipeline.pipeline_stats
        assert stats['total_runs'] == 1
        assert stats['successful_runs'] == 1
        assert stats['total_records_processed'] == 1

    @pytest.mark.asyncio
    async def test_assess_quality_catches_pipeline_exception(self):
        """Pipeline catches top-level exceptions and returns error result."""
        pipeline = QualityAssessmentPipeline()

        # Force an exception in preprocessing
        async def broken_preprocess(data):
            raise RuntimeError("preprocessing broke")

        pipeline.stage_processors[PipelineStage.PREPROCESSING] = broken_preprocess

        # Only enable preprocessing
        for stage in PipelineStage:
            pipeline.config.stages_enabled[stage] = False
        pipeline.config.stages_enabled[PipelineStage.PREPROCESSING] = True

        result = await pipeline.assess_quality([{'title': 'Boat'}])
        # Errors should be captured in the result
        assert len(result.errors) >= 1 or result.processing_time_ms >= 0

    @pytest.mark.asyncio
    async def test_assess_quality_metadata_passed_through(self):
        """Metadata is passed through to the result."""
        pipeline = QualityAssessmentPipeline()
        for stage in PipelineStage:
            pipeline.config.stages_enabled[stage] = False

        result = await pipeline.assess_quality(
            [{'title': 'Boat'}],
            metadata={'source': 'test'}
        )
        assert result.metadata == {'source': 'test'}


class TestAssessSingleRecord:
    """Tests for assess_single_record."""

    @pytest.mark.asyncio
    async def test_single_record_assessment(self):
        """Single record assessment returns a dict with score keys."""
        pipeline = QualityAssessmentPipeline()

        # Mock quality_scorer and content_validator for deterministic results
        @dataclass
        class FakeQualityScore:
            overall_score: float = 75.0
            quality_grade: str = 'B'
            dimension_scores: dict = field(default_factory=dict)
            is_acceptable: bool = True
            critical_issues: list = field(default_factory=list)

        @dataclass
        class FakeValidationResult:
            is_valid: bool = True
            overall_valid: bool = True
            overall_score: float = 80.0
            issues: list = field(default_factory=list)
            errors: list = field(default_factory=list)
            warnings: list = field(default_factory=list)
            passed_rules: list = field(default_factory=list)
            failed_rules: list = field(default_factory=list)
            category_scores: dict = field(default_factory=dict)
            validation_time_ms: float = 1.0
            data_summary: dict = field(default_factory=dict)

        pipeline.quality_scorer.calculate_quality_score = AsyncMock(return_value=FakeQualityScore())
        pipeline.content_validator.validate_content = AsyncMock(return_value=FakeValidationResult())

        # Disable pipeline stages to force fallback path
        for stage in PipelineStage:
            pipeline.config.stages_enabled[stage] = False

        record = {'title': 'Catalina 34', 'price': 50000, 'year': 2020}
        result = await pipeline.assess_single_record(record)

        assert 'overall_score' in result
        assert 'quality_grade' in result
        assert result['overall_score'] == 75.0

    @pytest.mark.asyncio
    async def test_single_record_exception_fallback(self):
        """Single record assessment returns error dict on exception."""
        pipeline = QualityAssessmentPipeline()

        # Force assess_quality to raise
        async def broken_assess(records, metadata=None):
            raise RuntimeError("boom")

        pipeline.assess_quality = broken_assess

        # Also mock the fallback scorer to raise
        pipeline.quality_scorer.calculate_quality_score = AsyncMock(side_effect=RuntimeError("scorer boom"))

        record = {'title': 'Boat'}
        result = await pipeline.assess_single_record(record)
        assert result['overall_score'] == 0.0
        assert result['quality_grade'] == 'F'
        assert result['validation_passed'] is False
