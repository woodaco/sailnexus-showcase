"""
Extraction Debug Capture System

Captures complete extraction runs from real websites for:
- Debugging exactly what the LLM produces
- Regression testing after code changes
- Identifying exactly what's working vs broken
- Building a library of test fixtures from real data
- Real-time visibility in the dashboard

Usage:
 # Enable capture in config
 EXTRACTION_DEBUG_CAPTURE=true

 # Or programmatically:
 from extraction.debug_capture import get_pipeline_capture
 capture = get_pipeline_capture()
 capture.start_capture(scraper_run_id, scraper_config_id, url)
 capture.record_stage("html_fetch", input_data, output_data, metadata)
 #... more stages
 await capture.finalize_and_send()
"""

import contextvars
import time
from datetime import datetime, timezone
from typing import Dict, Any, Optional, List
from dataclasses import dataclass, field

import structlog

logger = structlog.get_logger(__name__)
# Pipeline stage names (in order)
PIPELINE_STAGES = [
    "url_input",           # Stage 1: URL received
    "html_fetch",          # Stage 2: HTML fetching via Crawl4AI
    "content_analysis",    # Stage 3: Architecture analysis
    "content_cleaning",    # Stage 4: Footer/nav removal
    "markdown_conversion", # Stage 5: HTML to markdown (fixture extraction)
    "pattern_cache",       # Stage 6: Cache check
    "semantic_classification",  # Stage 7: Content type classification
    "prompt_construction", # Stage 8: LLM prompt building
    "llm_execution",       # Stage 9: LLM call
    "json_repair",         # Stage 10: JSON parsing/repair
    "post_processing",     # Stage 11: Field cleanup
    "validation",          # Stage 12: Schema validation
    "quality_assessment",  # Stage 13: Quality scoring
    "final_output"         # Stage 14: Final result
]


@dataclass
class PipelineStageCapture:
    """Captures a single stage of the extraction pipeline."""
    step_number: int
    stage_name: str
    timestamp: str
    duration_ms: float = 0.0
    success: bool = True
    error: Optional[str] = None
    input_data: Optional[Any] = None
    output_data: Optional[Any] = None
    metadata: Dict[str, Any] = field(default_factory=dict)
    decision: Optional[str] = None
    field_count: Optional[int] = None
    error_count: Optional[int] = None
    warning_count: Optional[int] = None
    # LLM-specific
    llm_model: Optional[str] = None
    token_count: Optional[int] = None
    repair_method_used: Optional[str] = None
    repair_notes: Optional[List[str]] = None
    # Validation-specific
    validation_errors: Optional[List[str]] = None
    validation_warnings: Optional[List[str]] = None
    # Quality scores
    completeness_score: Optional[float] = None
    semantic_relevance_score: Optional[float] = None
    schema_compliance_score: Optional[float] = None
    content_accuracy_score: Optional[float] = None
    extraction_confidence_score: Optional[float] = None

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for API submission (camelCase keys)."""
        return {
            "stepNumber": self.step_number,
            "stageName": self.stage_name,
            "timestamp": self.timestamp,
            "durationMs": self.duration_ms,
            "success": self.success,
            "error": self.error,
            "inputData": self.input_data,
            "outputData": self.output_data,
            "metadata": self.metadata,
            "decision": self.decision,
            "fieldCount": self.field_count,
            "errorCount": self.error_count,
            "warningCount": self.warning_count,
            "llmModel": self.llm_model,
            "tokenCount": self.token_count,
            "repairMethodUsed": self.repair_method_used,
            "repairNotes": self.repair_notes,
            "validationErrors": self.validation_errors,
            "validationWarnings": self.validation_warnings,
            "completenessScore": self.completeness_score,
            "semanticRelevanceScore": self.semantic_relevance_score,
            "schemaComplianceScore": self.schema_compliance_score,
            "contentAccuracyScore": self.content_accuracy_score,
            "extractionConfidenceScore": self.extraction_confidence_score
        }

    def to_dict_snake_case(self) -> Dict[str, Any]:
        """Convert to dictionary with snake_case keys for aspnet_client.py."""
        return {
            "step_number": self.step_number,
            "stage_name": self.stage_name,
            "timestamp": self.timestamp,
            "duration_ms": self.duration_ms,
            "success": self.success,
            "error": self.error,
            "input_data": self.input_data,
            "output_data": self.output_data,
            "metadata": self.metadata,
            "decision": self.decision,
            "field_count": self.field_count,
            "error_count": self.error_count,
            "warning_count": self.warning_count,
            "llm_model": self.llm_model,
            "token_count": self.token_count,
            "repair_method_used": self.repair_method_used,
            "repair_notes": self.repair_notes,
            "validation_errors": self.validation_errors,
            "validation_warnings": self.validation_warnings,
            "completeness_score": self.completeness_score,
            "semantic_relevance_score": self.semantic_relevance_score,
            "schema_compliance_score": self.schema_compliance_score,
            "content_accuracy_score": self.content_accuracy_score,
            "extraction_confidence_score": self.extraction_confidence_score
        }


class PipelineCapture:
    """
    Captures complete extraction pipeline runs for debugging and dashboard visibility.

    Records every stage of the extraction process so you can:
    1. See exactly what the LLM received and produced
    2. Debug failures at any stage
    3. Compare before/after when making code changes
    4. View in real-time in the dashboard
    """

    def __init__(self, enabled: bool = True):
        self.enabled = enabled
        self.scraper_run_id: Optional[int] = None
        self.scraper_config_id: Optional[int] = None
        self.source_url: str = ""
        self.stages: List[PipelineStageCapture] = []
        self._start_time: Optional[float] = None
        self._stage_start_time: Optional[float] = None
        self._current_stage: Optional[str] = None

        # Final result tracking
        self.extraction_success: bool = False
        self.final_stage: str = ""
        self.overall_error: Optional[str] = None
        self.quality_score: float = 0.0
        self.quality_level: str = "UNKNOWN"
        self.extracted_data: Optional[Dict[str, Any]] = None

        # Applied learning rules tracking
        self.applied_learning_rules: List[Dict[str, Any]] = []

        # Free-form capture-scoped metadata (e.g. JSON-LD ground truth pulled
        # out during template preprocessing). Distinct from per-stage metadata
        # on PipelineStageCapture — this carries values across stages.
        self.metadata: Dict[str, Any] = {}

        # Frontier metadata — set by record_frontier_metadata() so the
        # capture traces back to the frontier's scoring decision.
        self.frontier_score: Optional[float] = None
        self.frontier_category: Optional[str] = None
        self.frontier_score_tier: Optional[str] = None
        self.frontier_template_hash: Optional[str] = None

    def start_capture(self, scraper_run_id: int, scraper_config_id: int, url: str) -> None:
        """Start capturing a new extraction run."""
        if not self.enabled:
            return

        self._start_time = time.time()
        self.scraper_run_id = scraper_run_id
        self.scraper_config_id = scraper_config_id
        self.source_url = url
        self.stages = []
        self.extraction_success = False
        self.final_stage = ""
        self.overall_error = None
        self.quality_score = 0.0
        self.quality_level = "UNKNOWN"
        self.extracted_data = None
        self.applied_learning_rules = []
        self.metadata = {}
        self.frontier_score = None
        self.frontier_category = None
        self.frontier_score_tier = None
        self.frontier_template_hash = None

        # Record URL input stage
        self.record_stage(
            "url_input",
            input_data={"url": url},
            output_data={"url": url, "scraper_run_id": scraper_run_id},
            metadata={"scraper_config_id": scraper_config_id}
        )

        logger.info(f"Started pipeline capture for run {scraper_run_id}, URL: {url}")

    def start_stage(self, stage_name: str) -> None:
        """Start timing a stage."""
        if not self.enabled:
            return
        self._stage_start_time = time.time()
        self._current_stage = stage_name

    def record_stage(
        self,
        stage_name: str,
        input_data: Optional[Any] = None,
        output_data: Optional[Any] = None,
        metadata: Optional[Dict[str, Any]] = None,
        success: bool = True,
        error: Optional[str] = None,
        decision: Optional[str] = None,
        **kwargs
    ) -> None:
        """Record a completed pipeline stage."""
        if not self.enabled:
            return

        # Calculate duration
        duration_ms = 0.0
        if self._stage_start_time:
            duration_ms = (time.time() - self._stage_start_time) * 1000
            self._stage_start_time = None

        # Get step number
        step_number = PIPELINE_STAGES.index(stage_name) + 1 if stage_name in PIPELINE_STAGES else len(self.stages) + 1

        # Truncate large data for storage
        input_data = self._truncate_data(input_data)
        output_data = self._truncate_data(output_data)

        stage = PipelineStageCapture(
            step_number=step_number,
            stage_name=stage_name,
            timestamp=datetime.now(timezone.utc).isoformat(),
            duration_ms=duration_ms,
            success=success,
            error=error,
            input_data=input_data,
            output_data=output_data,
            metadata=metadata or {},
            decision=decision,
            **kwargs
        )
        self.stages.append(stage)

        # Update final stage
        self.final_stage = stage_name
        if not success:
            self.extraction_success = False
            if error and not self.overall_error:
                self.overall_error = error

        logger.debug(f"Recorded stage {stage_name} (success={success})")

    def record_llm_stage(
        self,
        prompt: str,
        response: str,
        model: str,
        success: bool = True,
        error: Optional[str] = None,
        token_count: Optional[int] = None,
        thinking_tokens: int = 0,
        output_tokens: int = 0,
        **kwargs
    ) -> None:
        """Record the LLM execution stage with full prompt and response."""
        if not self.enabled:
            return

        self.record_stage(
            "llm_execution",
            input_data={"prompt": prompt[:50000], "prompt_length": len(prompt)},
            output_data={
                "response": response[:50000] if response else None,
                "response_length": len(response) if response else 0,
                "has_markdown_wrapper": response.strip().startswith('```') if response else False,
                "brace_balance": response.count('{') - response.count('}') if response else 0,
                "thinking_tokens": thinking_tokens,
                "output_tokens": output_tokens,
            },
            metadata={
                "model": model,
                "token_count": token_count,
                "thinking_tokens": thinking_tokens,
                "output_tokens": output_tokens,
            },
            success=success,
            error=error,
            llm_model=model,
            token_count=token_count,
            decision=f"model={model}",
            **kwargs
        )

    def record_json_repair_stage(
        self,
        raw_json: str,
        parsed_data: Optional[Dict[str, Any]],
        method_used: str,
        success: bool,
        repair_notes: Optional[List[str]] = None,
        error: Optional[str] = None
    ) -> None:
        """Record the JSON repair stage."""
        if not self.enabled:
            return

        self.record_stage(
            "json_repair",
            input_data={"raw_json": raw_json[:20000], "raw_length": len(raw_json)},
            output_data=parsed_data,
            metadata={
                "method_used": method_used,
                "repair_notes": repair_notes or []
            },
            success=success,
            error=error,
            repair_method_used=method_used,
            repair_notes=repair_notes,
            decision=method_used,
            field_count=len(parsed_data) if parsed_data else 0
        )

    def record_validation_stage(
        self,
        data: Dict[str, Any],
        passed: bool,
        errors: List[str],
        warnings: List[str]
    ) -> None:
        """Record the validation stage."""
        if not self.enabled:
            return

        self.record_stage(
            "validation",
            input_data=data,
            output_data={"passed": passed, "errors": errors, "warnings": warnings},
            metadata={"error_count": len(errors), "warning_count": len(warnings)},
            success=passed,
            error=errors[0] if errors else None,
            validation_errors=errors,
            validation_warnings=warnings,
            error_count=len(errors),
            warning_count=len(warnings),
            decision="passed" if passed else "failed"
        )

    def record_quality_stage(
        self,
        quality_score: float,
        quality_level: str,
        completeness: float = 0.0,
        semantic_relevance: float = 0.0,
        schema_compliance: float = 0.0,
        content_accuracy: float = 0.0,
        extraction_confidence: float = 0.0
    ) -> None:
        """Record the quality assessment stage."""
        if not self.enabled:
            return

        self.quality_score = quality_score
        self.quality_level = quality_level

        self.record_stage(
            "quality_assessment",
            input_data=None,
            output_data={
                "quality_score": quality_score,
                "quality_level": quality_level
            },
            metadata={
                "completeness": completeness,
                "semantic_relevance": semantic_relevance,
                "schema_compliance": schema_compliance,
                "content_accuracy": content_accuracy,
                "extraction_confidence": extraction_confidence
            },
            success=quality_level not in ["FAILED", "POOR"],
            decision=quality_level,
            completeness_score=completeness,
            semantic_relevance_score=semantic_relevance,
            schema_compliance_score=schema_compliance,
            content_accuracy_score=content_accuracy,
            extraction_confidence_score=extraction_confidence
        )

    def record_final_output(
        self,
        success: bool,
        extracted_data: Optional[Dict[str, Any]] = None,
        error: Optional[str] = None
    ) -> None:
        """Record the final output stage."""
        if not self.enabled:
            return

        self.extraction_success = success
        self.extracted_data = extracted_data
        if error:
            self.overall_error = error

        self.record_stage(
            "final_output",
            input_data=None,
            output_data=extracted_data,
            metadata={"field_count": len(extracted_data) if extracted_data else 0},
            success=success,
            error=error,
            decision="success" if success else "failed",
            field_count=len(extracted_data) if extracted_data else 0
        )

    def record_applied_learning_rule(
        self,
        rule_id: str,
        rule_name: str,
        rule_type: str,
        confidence_score: float = 0.0,
        impact_score: float = 0.0,
        was_successful: bool = True,
        rule_category: Optional[str] = None,
        description: Optional[str] = None,
        effect: Optional[str] = None,
        applied_at_stage: Optional[str] = None
    ) -> None:
        """Record a learning rule that was applied during extraction.

        Args:
        rule_id: Unique identifier of the learning rule
        rule_name: Human-readable name of the rule
        rule_type: Type of rule (extraction, navigation, validation, etc.)
        confidence_score: Confidence score of the rule (0.0-1.0)
        impact_score: Impact score of applying this rule (0.0-1.0)
        was_successful: Whether the rule was successfully applied
        rule_category: Category of the rule
        description: Description of what the rule does
        effect: Effect or outcome of applying the rule
        applied_at_stage: Pipeline stage at which the rule was applied
        """
        if not self.enabled:
            return

        self.applied_learning_rules.append({
            "rule_id": rule_id,
            "rule_name": rule_name,
            "rule_type": rule_type,
            "rule_category": rule_category,
            "description": description,
            "confidence_score": confidence_score,
            "impact_score": impact_score,
            "was_successful": was_successful,
            "effect": effect,
            "applied_at_stage": applied_at_stage or self._current_stage
        })

        logger.debug(
            f"📚 Recorded applied learning rule: {rule_name} ({rule_type}) "
            f"at stage {applied_at_stage or self._current_stage}"
        )

    def record_applied_learning_rules_from_info(
        self,
        learned_rules_info: Optional[Dict[str, Any]],
        domain: str = ""
    ) -> None:
        """Record learning rules from the learned_rules_info dictionary.

        This is a convenience method to record learning rules from the format
        returned by the learned_rules_service.

        Args:
        learned_rules_info: Dictionary with rules_count, avoid_selectors_count, etc.
        domain: The domain these rules apply to
        """
        if not self.enabled or not learned_rules_info:
            return

        rules_count = learned_rules_info.get('rules_count', 0)
        if rules_count <= 0:
            return

        # Record aggregate rule info as a single "rule set" entry
        self.record_applied_learning_rule(
            rule_id=f"domain_ruleset_{domain}",
            rule_name=f"Domain Rules for {domain}",
            rule_type="domain_ruleset",
            rule_category="extraction",
            description=f"Applied {rules_count} learned rules for domain {domain}",
            confidence_score=0.8,  # High confidence for established rules
            impact_score=0.5,
            was_successful=True,
            effect=f"avoid_selectors={learned_rules_info.get('avoid_selectors_count', 0)}, "
                   f"validation_rules={learned_rules_info.get('validation_rules_count', 0)}, "
                   f"fields_requiring_validation={learned_rules_info.get('fields_requiring_validation', [])}",
            applied_at_stage="content_analysis"
        )

        logger.debug(f"Recorded domain ruleset: {rules_count} rules for {domain}")

    def record_frontier_metadata(
        self,
        score: float,
        category: str,
        score_tier: str,
        template_hash: str,
    ) -> None:
        """Record frontier scoring context on this capture.

        Called from the orchestrator's process_fn closure right after the
        frontier pops a URL. The metadata flows through to the .NET
        ExtractionPipelineCapture row so the fixture pipeline and the
        moderator review UI can see WHY this URL was chosen.
        """
        if not self.enabled:
            return
        self.frontier_score = score
        self.frontier_category = category
        self.frontier_score_tier = score_tier
        self.frontier_template_hash = template_hash

    def to_api_payload(self) -> Dict[str, Any]:
        """Convert capture to API payload for ASP.NET submission.

        Uses snake_case keys since report_pipeline_capture() in aspnet_client.py
        expects snake_case and handles the PascalCase conversion for ASP.NET.
        """
        total_duration_ms = 0.0
        if self._start_time:
            total_duration_ms = (time.time() - self._start_time) * 1000

        payload = {
            "scraper_run_id": self.scraper_run_id,
            "scraper_configuration_id": self.scraper_config_id,
            "source_url": self.source_url,
            "extraction_success": self.extraction_success,
            "final_stage": self.final_stage,
            "total_duration_ms": total_duration_ms,
            "overall_error": self.overall_error,
            "quality_score": self.quality_score,
            "quality_level": self.quality_level,
            "extracted_data": self.extracted_data,
            "steps": [stage.to_dict_snake_case() for stage in self.stages],
            "applied_learning_rules": self.applied_learning_rules,
        }

        # Frontier metadata — only present when the capture came from a
        # frontier-driven crawl (not from fixture re-extraction or
        # manual single-URL scrapes).
        if self.frontier_score is not None:
            payload["frontier_score"] = self.frontier_score
            payload["frontier_category"] = self.frontier_category
            payload["frontier_score_tier"] = self.frontier_score_tier
            payload["frontier_template_hash"] = self.frontier_template_hash

        return payload

    async def send_to_backend(self, aspnet_client=None) -> bool:
        """Send the capture to the ASP.NET backend."""
        if not self.enabled or not self.scraper_run_id:
            logger.debug(f"Skipping capture send: enabled={self.enabled}, run_id={self.scraper_run_id}")
            return False

        try:
            # Get client from global if not provided
            if aspnet_client is None:
                try:
                    from integrations.callback_publisher import get_callback_publisher
                    aspnet_client = get_callback_publisher()
                except ImportError:
                    logger.warning("Could not import global ASP.NET client")
                    return False

            if aspnet_client is None:
                logger.warning("No ASP.NET client available to send capture")
                return False

            payload = self.to_api_payload()

            # Use the new report_pipeline_capture method
            await aspnet_client.report_pipeline_capture(payload)
            logger.info(f"Sent pipeline capture for run {self.scraper_run_id}, URL: {self.source_url[:50]}...")
            return True
        except Exception as e:
            logger.error(f"Failed to send pipeline capture: {e}")
            return False

    def _truncate_data(self, data: Any, max_length: int = 100000) -> Any:
        """Truncate large data for storage."""
        if data is None:
            return None
        if isinstance(data, str):
            if len(data) > max_length:
                return data[:max_length] + f"... [truncated, total {len(data)} chars]"
            return data
        if isinstance(data, dict):
            result = {}
            for k, v in data.items():
                result[k] = self._truncate_data(v, max_length // 10)
            return result
        if isinstance(data, list):
            if len(data) > 100:
                return data[:100] + [f"... [truncated, total {len(data)} items]"]
            return [self._truncate_data(item, max_length // 10) for item in data]
        return data


# Task-local capture instance using contextvars to avoid race conditions
# in concurrent async environments. Each task gets its own PipelineCapture.
_capture_var: contextvars.ContextVar[Optional[PipelineCapture]] = contextvars.ContextVar(
    'pipeline_capture', default=None
)


def get_pipeline_capture() -> PipelineCapture:
    """Get the pipeline capture instance for the current async task/context."""
    capture = _capture_var.get()
    if capture is None:
        from config import config
        enabled = config.get_bool('EXTRACTION_DEBUG_CAPTURE', True)  # Default to enabled
        capture = PipelineCapture(enabled=enabled)
        _capture_var.set(capture)
    return capture


def enable_pipeline_capture() -> PipelineCapture:
    """Enable pipeline capture for the current async task/context."""
    capture = PipelineCapture(enabled=True)
    _capture_var.set(capture)
    return capture


def disable_pipeline_capture() -> None:
    """Disable pipeline capture for the current async task/context."""
    capture = PipelineCapture(enabled=False)
    _capture_var.set(capture)
