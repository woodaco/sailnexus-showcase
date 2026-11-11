"""Shared test framework types.

Extracted from `platform_test_runner.py` so mixins under
`testing/platform/` can import these without a circular import.
"""

from datetime import datetime
from typing import Any, Callable, Dict, List, Optional
from dataclasses import dataclass, field
from enum import Enum


class TestType(Enum):
    """Types of tests in the suite"""
    UNIT = "unit"
    INTEGRATION = "integration"
    PERFORMANCE = "performance"
    QUALITY = "quality"
    STRESS = "stress"
    REGRESSION = "regression"
    END_TO_END = "end_to_end"


class TestStatus(Enum):
    """Test execution status"""
    PENDING = "pending"
    RUNNING = "running"
    PASSED = "passed"
    FAILED = "failed"
    SKIPPED = "skipped"
    ERROR = "error"


class TestPriority(Enum):
    """Test priority levels"""
    CRITICAL = 1
    HIGH = 2
    MEDIUM = 3
    LOW = 4


@dataclass
class TestResult:
    """Individual test result"""
    test_id: str
    test_name: str
    test_type: TestType
    status: TestStatus

    # Execution details
    start_time: datetime
    end_time: Optional[datetime] = None
    duration_seconds: float = 0.0

    # Results
    success: bool = False
    error_message: Optional[str] = None
    stack_trace: Optional[str] = None
    assertions_passed: int = 0
    assertions_failed: int = 0

    # Performance metrics
    performance_metrics: Dict[str, float] = field(default_factory=dict)
    resource_usage: Dict[str, float] = field(default_factory=dict)

    # Context
    test_data: Dict[str, Any] = field(default_factory=dict)
    environment: Dict[str, Any] = field(default_factory=dict)


@dataclass
class TestSuite:
    """Test suite configuration"""
    suite_id: str
    suite_name: str
    test_functions: List[Callable]
    test_type: TestType
    priority: TestPriority

    # Configuration
    timeout_seconds: int = 300
    retry_count: int = 0
    parallel_execution: bool = False

    # Dependencies
    depends_on: List[str] = field(default_factory=list)
    setup_function: Optional[Callable] = None
    teardown_function: Optional[Callable] = None

    # Metadata
    description: str = ""
    tags: List[str] = field(default_factory=list)
