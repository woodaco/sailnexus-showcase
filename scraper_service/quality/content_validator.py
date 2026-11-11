"""
Content Validator
 content validation with rule-based and ML-based quality assessment.
Validates scraped sailboat data for completeness, accuracy, and consistency.
"""

import asyncio
import time
from typing import Dict, List, Optional, Any, Callable
from enum import Enum
from dataclasses import dataclass, field
from datetime import datetime
import statistics

from quality.content_validation.rules import RulesMixin
from quality.content_validation.core_validators import CoreValidatorsMixin
from quality.content_validation.advanced_validators import AdvancedValidatorsMixin

import structlog

logger = structlog.get_logger(__name__)
class ValidationSeverity(Enum):
    INFO = "info"
    WARNING = "warning"
    ERROR = "error"
    CRITICAL = "critical"


class ValidationCategory(Enum):
    COMPLETENESS = "completeness"
    ACCURACY = "accuracy"
    CONSISTENCY = "consistency"
    FORMAT = "format"
    BUSINESS_LOGIC = "business_logic"
    DATA_INTEGRITY = "data_integrity"


@dataclass
class ValidationRule:
    """Validation rule definition"""
    rule_id: str
    name: str
    description: str
    category: ValidationCategory
    severity: ValidationSeverity
    validator_func: Callable[[Any], bool]
    error_message: str
    required_fields: List[str] = field(default_factory=list)
    enabled: bool = True
    weight: float = 1.0
    metadata: Dict[str, Any] = field(default_factory=dict)


@dataclass
class ValidationIssue:
    """Individual validation issue"""
    rule_id: str
    field: Optional[str]
    severity: ValidationSeverity
    message: str
    value: Any = None
    suggestion: Optional[str] = None
    metadata: Dict[str, Any] = field(default_factory=dict)


@dataclass
class ValidationResult:
    """Complete validation result"""
    is_valid: bool
    overall_score: float
    issues: List[ValidationIssue]
    passed_rules: List[str]
    failed_rules: List[str]
    category_scores: Dict[ValidationCategory, float]
    validation_time_ms: float
    data_summary: Dict[str, Any]
    timestamp: datetime = field(default_factory=datetime.utcnow)


class ContentValidator(
    RulesMixin,
    CoreValidatorsMixin,
    AdvancedValidatorsMixin,
):
    """ content validation system for sailboat data"""

    def __init__(self):
        self.validation_rules = {}
        self.custom_validators = {}
        self.validation_history = []
        self.performance_metrics = {
            'total_validations': 0,
            'avg_validation_time_ms': 0,
            'rules_executed': 0,
            'issues_found': 0,
            'avg_score': 0.0
        }
        self.sailboat_schema = self._initialize_sailboat_schema()
        self._initialize_core_rules()

    async def validate_content(self, data: Dict[str, Any], rules_subset: Optional[List[str]] = None) -> ValidationResult:
        """Validate content against all or subset of rules"""
        start_time = time.time()

        try:
            # Detect if this is boat content
            is_boat_content = self._is_boat_content(data)
            if is_boat_content:
                logger.debug("Detected boat content - using relaxed validation rules")

            issues = []
            passed_rules = []
            failed_rules = []
            category_scores = {cat: 0.0 for cat in ValidationCategory}
            category_counts = {cat: 0 for cat in ValidationCategory}

            # Determine which rules to run
            rules_to_run = (
                {k: v for k, v in self.validation_rules.items() if k in rules_subset}
                if rules_subset
                else self.validation_rules
            )

            # Run validation rules
            for rule_id, rule in rules_to_run.items():
                if not rule.enabled:
                    continue

                try:
                    # Check if required fields are present
                    if rule.required_fields:
                        missing_fields = [f for f in rule.required_fields if f not in data]
                        if missing_fields and rule_id != "REQ_FIELDS":
                            # Skip rule if required fields are missing (except the required fields check itself)
                            continue

                    # Run validator
                    is_valid = await self._execute_validator(rule, data)

                    if is_valid:
                        passed_rules.append(rule_id)
                        category_scores[rule.category] += rule.weight
                    else:
                        failed_rules.append(rule_id)
                        issue = await self._create_validation_issue(rule, data)
                        issues.append(issue)

                    category_counts[rule.category] += 1

                except Exception as e:
                    logger.error(f"Error running validation rule {rule_id}: {e}")
                    failed_rules.append(rule_id)
                    issues.append(ValidationIssue(
                        rule_id=rule_id,
                        field=None,
                        severity=ValidationSeverity.ERROR,
                        message=f"Validation rule execution failed: {str(e)}"
                    ))

            # Calculate category scores (percentage passed)
            for category in ValidationCategory:
                if category_counts[category] > 0:
                    category_scores[category] = (category_scores[category] / category_counts[category]) * 100
                else:
                    category_scores[category] = 100  # No rules in category = perfect score

            # Calculate overall score
            overall_score = self._calculate_overall_score(category_scores, issues)

            # Determine if content is valid - more lenient for boat content
            critical_issues = [i for i in issues if i.severity == ValidationSeverity.CRITICAL]
            error_issues = [i for i in issues if i.severity == ValidationSeverity.ERROR]

            if is_boat_content:
                is_valid = len(critical_issues) == 0 and len(error_issues) <= 4  # Allow up to 4 errors for boats
            else:
                is_valid = len(critical_issues) == 0 and len(error_issues) <= 2  # Standard validation

            # Create data summary
            data_summary = self._create_data_summary(data)

            validation_time = (time.time() - start_time) * 1000

            result = ValidationResult(
                is_valid=is_valid,
                overall_score=overall_score,
                issues=issues,
                passed_rules=passed_rules,
                failed_rules=failed_rules,
                category_scores=category_scores,
                validation_time_ms=validation_time,
                data_summary=data_summary
            )

            # Update metrics
            self._update_metrics(result)

            # Store in history (keep last 1000)
            self.validation_history.append({
                'timestamp': result.timestamp.isoformat(),
                'score': result.overall_score,
                'is_valid': result.is_valid,
                'issues_count': len(result.issues)
            })

            if len(self.validation_history) > 1000:
                self.validation_history = self.validation_history[-1000:]

            return result

        except Exception as e:
            logger.error(f"Content validation failed: {e}")
            return ValidationResult(
                is_valid=False,
                overall_score=0.0,
                issues=[ValidationIssue(
                    rule_id="VALIDATION_ERROR",
                    field=None,
                    severity=ValidationSeverity.CRITICAL,
                    message=f"Validation system error: {str(e)}"
                )],
                passed_rules=[],
                failed_rules=list(rules_to_run.keys()) if 'rules_to_run' in locals() else [],
                category_scores={cat: 0.0 for cat in ValidationCategory},
                validation_time_ms=(time.time() - start_time) * 1000,
                data_summary={}
            )

    async def _execute_validator(self, rule: ValidationRule, data: Dict[str, Any]) -> bool:
        """Execute a validation rule"""
        try:
            if asyncio.iscoroutinefunction(rule.validator_func):
                return await rule.validator_func(data)
            else:
                return rule.validator_func(data)
        except Exception as e:
            logger.error(f"Validator {rule.rule_id} failed: {e}")
            return False

    async def _create_validation_issue(self, rule: ValidationRule, data: Dict[str, Any]) -> ValidationIssue:
        """Create validation issue from failed rule"""
        # Determine which field caused the issue
        affected_field = None
        if rule.required_fields:
            for field in rule.required_fields:
                if field not in data or not data[field]:
                    affected_field = field
                    break
            if not affected_field:
                affected_field = rule.required_fields[0]  # Default to first required field

        # Format error message
        error_message = rule.error_message
        if rule.rule_id == "REQ_FIELDS":
            missing_fields = [f for f in self.sailboat_schema['required_fields'] if f not in data]
            error_message = error_message.format(missing_fields=', '.join(missing_fields))

        # Generate suggestion if possible
        suggestion = self._generate_suggestion(rule, data, affected_field)

        return ValidationIssue(
            rule_id=rule.rule_id,
            field=affected_field,
            severity=rule.severity,
            message=error_message,
            value=data.get(affected_field) if affected_field else None,
            suggestion=suggestion,
            metadata={'rule_name': rule.name}
        )

    def _calculate_overall_score(self, category_scores: Dict[ValidationCategory, float], issues: List[ValidationIssue]) -> float:
        """Calculate overall validation score"""
        # Base score from category averages
        base_score = sum(category_scores.values()) / len(category_scores)

        # Apply penalties for issues
        penalty = 0
        for issue in issues:
            if issue.severity == ValidationSeverity.CRITICAL:
                penalty += 25
            elif issue.severity == ValidationSeverity.ERROR:
                penalty += 10
            elif issue.severity == ValidationSeverity.WARNING:
                penalty += 5
            else:  # INFO
                penalty += 1

        final_score = max(0, base_score - penalty)
        return min(100, final_score)

    def _create_data_summary(self, data: Dict[str, Any]) -> Dict[str, Any]:
        """Create summary of data for reporting"""
        return {
            'total_fields': len(data),
            'required_fields_present': len([f for f in self.sailboat_schema['required_fields'] if f in data]),
            'optional_fields_present': len([f for f in self.sailboat_schema['optional_fields'] if f in data]),
            'empty_fields': len([k for k, v in data.items() if not v or str(v).strip() == '']),
            'field_coverage': (len([f for f in self.sailboat_schema['required_fields'] if f in data]) /
                             len(self.sailboat_schema['required_fields'])) * 100,
            'has_price': 'price' in data and data['price'],
            'has_images': 'images' in data and data['images'],
            'has_description': 'description' in data and len(str(data.get('description', ''))) > 20
        }

    def _update_metrics(self, result: ValidationResult):
        """Update performance metrics"""
        self.performance_metrics['total_validations'] += 1
        self.performance_metrics['rules_executed'] += len(result.passed_rules) + len(result.failed_rules)
        self.performance_metrics['issues_found'] += len(result.issues)

        # Update average validation time
        current_avg = self.performance_metrics['avg_validation_time_ms']
        total_count = self.performance_metrics['total_validations']
        new_avg = ((current_avg * (total_count - 1)) + result.validation_time_ms) / total_count
        self.performance_metrics['avg_validation_time_ms'] = new_avg

        # Update average score
        current_avg_score = self.performance_metrics['avg_score']
        new_avg_score = ((current_avg_score * (total_count - 1)) + result.overall_score) / total_count
        self.performance_metrics['avg_score'] = new_avg_score

    def get_validation_stats(self) -> Dict[str, Any]:
        """Get validation statistics"""
        if not self.validation_history:
            return {'message': 'No validation history available'}

        recent_scores = [v['score'] for v in self.validation_history[-100:]]  # Last 100 validations
        recent_validity = [v['is_valid'] for v in self.validation_history[-100:]]

        return {
            'total_validations': len(self.validation_history),
            'recent_average_score': statistics.mean(recent_scores) if recent_scores else 0,
            'recent_validity_rate': sum(recent_validity) / len(recent_validity) if recent_validity else 0,
            'active_rules': len([r for r in self.validation_rules.values() if r.enabled]),
            'performance_metrics': self.performance_metrics
        }

    def export_validation_report(self, result: ValidationResult) -> str:
        """Export detailed validation report"""
        report_lines = [
            "=" * 60,
            "SAILBOAT DATA VALIDATION REPORT",
            "=" * 60,
            f"Timestamp: {result.timestamp.isoformat()}",
            f"Overall Score: {result.overall_score:.1f}/100",
            f"Status: {'VALID' if result.is_valid else 'INVALID'}",
            f"Validation Time: {result.validation_time_ms:.1f}ms",
            "",
            "CATEGORY SCORES:",
            "-" * 20
        ]

        for category, score in result.category_scores.items():
            report_lines.append(f"{category.value.title()}: {score:.1f}%")

        if result.issues:
            report_lines.extend([
                "",
                f"ISSUES FOUND ({len(result.issues)}):",
                "-" * 20
            ])

            for issue in result.issues:
                report_lines.extend([
                    f"• {issue.severity.value.upper()}: {issue.message}",
                    f"  Field: {issue.field or 'N/A'}",
                    f"  Value: {issue.value}",
                    f"  Suggestion: {issue.suggestion or 'N/A'}",
                    ""
                ])

        report_lines.extend([
            f"PASSED RULES ({len(result.passed_rules)}): {', '.join(result.passed_rules)}",
            f"FAILED RULES ({len(result.failed_rules)}): {', '.join(result.failed_rules)}",
            "",
            "DATA SUMMARY:",
            "-" * 20
        ])

        for key, value in result.data_summary.items():
            report_lines.append(f"{key.replace('_', ' ').title()}: {value}")

        return "\n".join(report_lines)


__all__ = [
    "ValidationSeverity",
    "ValidationCategory",
    "ValidationRule",
    "ValidationIssue",
    "ValidationResult",
    "ContentValidator",
]
