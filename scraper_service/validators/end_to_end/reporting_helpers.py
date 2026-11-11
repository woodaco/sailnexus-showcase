"""Report summary, recommendations, logging, cleanup.

Auto-extracted from end_to_end_validator.py during the validator split.
Behavior unchanged. State (self.* attributes) lives on EndToEndValidator.
"""

from typing import Any, Dict, List

from utils.logging_setup import get_logger

from validators.end_to_end_validator import (
    ValidationStatus,
    TestCategory,
    EndToEndValidationReport,
)

logger = get_logger(__name__)


def __getattr__(name):
    # Forward to validators.end_to_end_validator so mock.patch reaches mixins.
    if name in ('config',):
        from validators import end_to_end_validator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class ReportingHelpersMixin:
    def _generate_summary(self, report: EndToEndValidationReport) -> Dict[str, Any]:
        """Generate summary"""
        category_stats = {}
        for category in TestCategory:
            category_results = [r for r in report.results if r.category == category]
            if category_results:
                category_stats[category.value] = {
                    "total": len(category_results),
                    "passed": sum(1 for r in category_results if r.status == ValidationStatus.PASSED),
                    "failed": sum(1 for r in category_results if r.status == ValidationStatus.FAILED),
                    "warnings": sum(1 for r in category_results if r.status == ValidationStatus.WARNING),
                    "skipped": sum(1 for r in category_results if r.status == ValidationStatus.SKIPPED),
                    "avg_duration_ms": sum(r.duration_ms for r in category_results) / len(category_results)
                }
        
        return {
            "test_run_id": report.test_run_id,
            "overall_status": report.overall_status.value,
            "success_rate": report.passed_tests / report.total_tests if report.total_tests > 0 else 0,
            "total_duration_seconds": report.total_duration_ms / 1000,
            "category_breakdown": category_stats,
            "critical_failures": [
                {
                    "test": r.test_name,
                    "category": r.category.value,
                    "message": r.message,
                    "error": r.error
                }
                for r in report.results 
                if r.status == ValidationStatus.FAILED and r.category in [TestCategory.CONNECTIVITY, TestCategory.DATA_FLOW]
            ],
            "recommendations": self._generate_recommendations(report)
        }
    
    def _generate_recommendations(self, report: EndToEndValidationReport) -> List[str]:
        """Generate recommendations based on test results"""
        recommendations = []
        
        failed_tests = [r for r in report.results if r.status == ValidationStatus.FAILED]
        warning_tests = [r for r in report.results if r.status == ValidationStatus.WARNING]
        
        if any(r.category == TestCategory.CONNECTIVITY for r in failed_tests):
            recommendations.append("Check network connectivity and service availability")
        
        if any(r.category == TestCategory.AUTHENTICATION for r in failed_tests):
            recommendations.append("Verify API keys and authentication configuration")
        
        if any(r.category == TestCategory.PERFORMANCE for r in failed_tests + warning_tests):
            recommendations.append("Consider performance optimization and resource allocation")
        
        if any(r.category == TestCategory.CALLBACK for r in warning_tests):
            recommendations.append("Ensure ASP.NET Core backend is properly configured for callbacks")
        
        if len(failed_tests) > len(report.results) * 0.5:
            recommendations.append("Consider reviewing service configuration and dependencies")
        
        return recommendations
    
    def _log_validation_results(self, report: EndToEndValidationReport):
        """Log validation results"""
        logger.info(f"🔍 End-to-End Validation Complete: {report.test_run_id}")
        logger.info(f"   Overall Status: {report.overall_status.value.upper()}")
        logger.info(f"   Duration: {report.total_duration_ms/1000:.1f}s")
        logger.info(f"   Tests: {report.passed_tests} passed, {report.failed_tests} failed, {report.warning_tests} warnings, {report.skipped_tests} skipped")
        
        if report.failed_tests > 0:
            logger.error("❌ Failed Tests:")
            for result in report.results:
                if result.status == ValidationStatus.FAILED:
                    logger.error(f"   - {result.test_name}: {result.message}")
        
        if report.warning_tests > 0:
            logger.warning("⚠️  Warning Tests:")
            for result in report.results:
                if result.status == ValidationStatus.WARNING:
                    logger.warning(f"   - {result.test_name}: {result.message}")
        
        if report.summary.get("recommendations"):
            logger.info("💡 Recommendations:")
            for rec in report.summary["recommendations"]:
                logger.info(f"   - {rec}")
    
    async def cleanup(self):
        """Cleanup validator resources.

        The session is shared via transport.http_pool and owned by
        transport.http_pool.close_all() at process shutdown; nothing
        to do here.
        """
        return


# Global validator instance.
# String annotation to avoid a circular import: this module is loaded by
# validators/end_to_end/__init__.py, which is imported by
# validators/end_to_end_validator.py before EndToEndValidator is defined.
_validator: "Optional[EndToEndValidator]" = None  # noqa: F821

