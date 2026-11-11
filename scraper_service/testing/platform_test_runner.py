"""
Platform Test Runner

Testing framework for validating all components of the adaptive
sailboat discovery system including integration tests, performance tests,
and quality assurance checks.
"""

import asyncio
import time
import traceback
from datetime import datetime, timezone
from typing import Dict, List, Optional, Any, Callable
from collections import defaultdict

import structlog

logger = structlog.get_logger(__name__)

from .test_types import (
    TestType,
    TestStatus,
    TestPriority,
    TestResult,
    TestSuite,
)
from .platform import (
    OrchestratorTestsMixin,
    PredictorTestsMixin,
    GraphTestsMixin,
    IntegrationTestsMixin,
    PerformanceTestsMixin,
    QualityTestsMixin,
    EndToEndTestsMixin,
    ProductionTestsMixin,
)


class PlatformTestRunner(
    OrchestratorTestsMixin,
    PredictorTestsMixin,
    GraphTestsMixin,
    IntegrationTestsMixin,
    PerformanceTestsMixin,
    QualityTestsMixin,
    EndToEndTestsMixin,
    ProductionTestsMixin,
):
    """
    testing and validation system for the adaptive platform
    """
    
    def __init__(self, orchestrator=None, scheduler=None, predictor=None, graph_evolution=None):
        self.orchestrator = orchestrator
        self.scheduler = scheduler
        self.predictor = predictor
        self.graph_evolution = graph_evolution
        
        # Test registry
        self.test_suites: Dict[str, TestSuite] = {}
        self.test_results: Dict[str, TestResult] = {}
        self.test_history = defaultdict(list)
        
        # Execution tracking
        self.running_tests: Dict[str, TestResult] = {}
        self.test_queue = asyncio.Queue()
        
        # Test data and fixtures
        self.test_data = self._initialize_test_data()
        self.test_fixtures = {}
        
        # Validation metrics
        self.validation_metrics = {
            'total_tests_run': 0,
            'tests_passed': 0,
            'tests_failed': 0,
            'average_test_duration': 0.0,
            'success_rate': 0.0,
            'critical_failures': 0,
            'performance_regressions': 0
        }
        
        # Configuration
        self.test_config = {
            'max_parallel_tests': 5,
            'default_timeout': 300,
            'retry_failed_tests': True,
            'generate_reports': True,
            'continuous_monitoring': True
        }
        
        # Initialize test suites
        self._register_test_suites()
    
    def _initialize_test_data(self) -> Dict[str, Any]:
        """Initialize test data and mock objects"""
        return {
            'sample_boats': [
                {
                    'make': 'Catalina',
                    'model': '34',
                    'year': 2005,
                    'length_overall': 34.0,
                    'beam': 11.5,
                    'draft': 5.5,
                    'displacement': 13500,
                    'sail_area': 560,
                    'price': 85000
                },
                {
                    'make': 'Hunter',
                    'model': '38',
                    'year': 2008,
                    'length_overall': 38.0,
                    'beam': 12.0,
                    'draft': 6.0,
                    'displacement': 16800,
                    'sail_area': 680,
                    'price': 125000
                },
                {
                    'make': 'Beneteau',
                    'model': 'Oceanis 40',
                    'year': 2015,
                    'length_overall': 39.9,
                    'beam': 12.9,
                    'draft': 6.2,
                    'displacement': 18500,
                    'sail_area': 825,
                    'price': 185000
                }
            ],
            'sample_urls': [
                'https://www.yachtworld.com/boats-for-sale/sailboats/',
                'https://www.boats.com/boats-for-sale/sailboat/',
                'https://www.boattrader.com/boats/type-sail/'
            ],
            'sample_content': {
 'yacht_listing': '''
 <div class="boat-listing">
 <h1>2005 Catalina 34 Sailboat</h1>
 <div class="price">$85,000</div>
 <div class="specifications">
 <span>Length: 34 ft</span>
 <span>Beam: 11.5 ft</span>
 <span>Draft: 5.5 ft</span>
 </div>
 </div>
 ''',
                'invalid_content': '<html><body>No boat content here</body></html>',
                'empty_content': ''
            }
        }
    
    def _register_test_suites(self):
        """Register all test suites"""
        try:
            # Unit tests
            self._register_unit_tests()
            
            # Integration tests
            self._register_integration_tests()
            
            # Performance tests
            self._register_performance_tests()
            
            # Quality tests
            self._register_quality_tests()
            
            # End-to-end tests
            self._register_end_to_end_tests()
            
            logger.info(f"✅ Registered {len(self.test_suites)} test suites")
            
        except Exception as e:
            logger.error(f"Failed to register test suites: {e}")
    
    def _register_unit_tests(self):
        """Register unit test suites"""
        # Adaptive Learning Orchestrator Tests
        self.register_test_suite(TestSuite(
            suite_id="unit_orchestrator",
            suite_name="Adaptive Learning Orchestrator Unit Tests",
            test_functions=[
                self._test_orchestrator_initialization,
                self._test_orchestrator_discovery_coordination,
                self._test_orchestrator_pattern_integration,
                self._test_orchestrator_error_handling
            ],
            test_type=TestType.UNIT,
            priority=TestPriority.CRITICAL,
            description="Unit tests for the adaptive learning orchestrator"
        ))
        
        # Quality Predictor Tests
        self.register_test_suite(TestSuite(
            suite_id="unit_predictor",
            suite_name="Quality Predictor Unit Tests", 
            test_functions=[
                self._test_predictor_feature_extraction,
                self._test_predictor_quality_prediction,
                self._test_predictor_model_learning,
                self._test_predictor_caching
            ],
            test_type=TestType.UNIT,
            priority=TestPriority.HIGH,
            description="Unit tests for the quality prediction system"
        ))
        
        # Knowledge Graph Tests
        self.register_test_suite(TestSuite(
            suite_id="unit_graph",
            suite_name="Knowledge Graph Unit Tests",
            test_functions=[
                self._test_graph_node_operations,
                self._test_graph_relationship_discovery,
                self._test_graph_evolution_rules,
                self._test_graph_validation
            ],
            test_type=TestType.UNIT,
            priority=TestPriority.HIGH,
            description="Unit tests for the knowledge graph evolution"
        ))
    
    def _register_integration_tests(self):
        """Register integration test suites"""
        self.register_test_suite(TestSuite(
            suite_id="integration_full_pipeline",
            suite_name="Full Pipeline Integration Tests",
            test_functions=[
                self._test_end_to_end_discovery_pipeline,
                self._test_orchestrator_scheduler_integration,
                self._test_predictor_orchestrator_integration,
                self._test_graph_learning_integration
            ],
            test_type=TestType.INTEGRATION,
            priority=TestPriority.CRITICAL,
            description="Integration tests for component interactions"
        ))
    
    def _register_performance_tests(self):
        """Register performance test suites"""
        self.register_test_suite(TestSuite(
            suite_id="performance_load",
            suite_name="Performance and Load Tests",
            test_functions=[
                self._test_concurrent_discovery_performance,
                self._test_prediction_latency,
                self._test_graph_evolution_performance,
                self._test_memory_usage_under_load
            ],
            test_type=TestType.PERFORMANCE,
            priority=TestPriority.HIGH,
            timeout_seconds=600,
            description="Performance and scalability tests"
        ))
    
    def _register_quality_tests(self):
        """Register quality assurance test suites"""
        self.register_test_suite(TestSuite(
            suite_id="quality_extraction",
            suite_name="Extraction Quality Tests",
            test_functions=[
                self._test_extraction_accuracy,
                self._test_duplicate_detection_accuracy,
                self._test_specification_enrichment_quality,
                self._test_data_consistency
            ],
            test_type=TestType.QUALITY,
            priority=TestPriority.HIGH,
            description="Quality assurance for extraction processes"
        ))
    
    def _register_end_to_end_tests(self):
        """Register end-to-end test suites"""
        self.register_test_suite(TestSuite(
            suite_id="e2e_discovery",
            suite_name="End-to-End Discovery Tests",
            test_functions=[
                self._test_complete_sailboat_discovery,
                self._test_adaptive_learning_cycle,
                self._test_system_resilience,
                self._test_data_quality_improvement
            ],
            test_type=TestType.END_TO_END,
            priority=TestPriority.CRITICAL,
            timeout_seconds=900,
            description="End-to-end system validation"
        ))
        
        # Production validation test suite
        self.register_test_suite(TestSuite(
            suite_id="production_validation",
            suite_name="Production Hardening Validation Tests",
            test_functions=[
                self._test_circuit_breaker_functionality,
                self._test_rate_limiting_enforcement,
                self._test_security_headers_validation,
                self._test_request_tracing_functionality,
                self._test_connection_pool_health,
                self._test_production_monitoring_integration
            ],
            test_type=TestType.END_TO_END,
            priority=TestPriority.HIGH,
            timeout_seconds=600,
            description="Production hardening and security validation"
        ))
    
    def register_test_suite(self, test_suite: TestSuite):
        """Register a test suite"""
        self.test_suites[test_suite.suite_id] = test_suite
        logger.debug(f"Registered test suite: {test_suite.suite_name}")
    
    async def run_all_tests(self, test_types: Optional[List[TestType]] = None) -> Dict[str, Any]:
        """Run all registered tests"""
        try:
            logger.info("🧪 Starting platform test runner execution")
            start_time = datetime.now(timezone.utc)
            
            # Filter test suites by type if specified
            suites_to_run = []
            for suite in self.test_suites.values():
                if test_types is None or suite.test_type in test_types:
                    suites_to_run.append(suite)
            
            # Sort by priority
            suites_to_run.sort(key=lambda s: s.priority.value)
            
            # Execute test suites
            results = {}
            for suite in suites_to_run:
                logger.info(f"🔬 Running test suite: {suite.suite_name}")
                suite_results = await self._run_test_suite(suite)
                results[suite.suite_id] = suite_results
            
            # Generate report
            end_time = datetime.now(timezone.utc)
            report = self._generate_test_report(results, start_time, end_time)
            
            logger.info(f"✅ Test suite execution completed: {report['summary']['success_rate']:.1f}% success rate")
            
            return report
            
        except Exception as e:
            logger.error(f"Test suite execution failed: {e}")
            return {'error': str(e), 'summary': {'success_rate': 0.0}}
    
    async def _run_test_suite(self, suite: TestSuite) -> Dict[str, Any]:
        """Run a single test suite"""
        try:
            suite_start = datetime.now(timezone.utc)
            test_results = []
            
            # Setup
            if suite.setup_function:
                try:
                    await suite.setup_function()
                except Exception as e:
                    logger.error(f"Setup failed for {suite.suite_name}: {e}")
                    return {'error': f'Setup failed: {e}', 'tests': []}
            
            # Run tests
            if suite.parallel_execution:
                # Run tests in parallel
                tasks = []
                for test_func in suite.test_functions:
                    task = asyncio.create_task(self._run_single_test(test_func, suite))
                    tasks.append(task)
                
                test_results = await asyncio.gather(*tasks, return_exceptions=True)
            else:
                # Run tests sequentially
                for test_func in suite.test_functions:
                    result = await self._run_single_test(test_func, suite)
                    test_results.append(result)
            
            # Teardown
            if suite.teardown_function:
                try:
                    await suite.teardown_function()
                except Exception as e:
                    logger.warning(f"Teardown failed for {suite.suite_name}: {e}")
            
            # Calculate suite metrics
            suite_end = datetime.now(timezone.utc)
            suite_duration = (suite_end - suite_start).total_seconds()
            
            passed_tests = len([r for r in test_results if isinstance(r, TestResult) and r.status == TestStatus.PASSED])
            total_tests = len(test_results)
            
            return {
                'suite_name': suite.suite_name,
                'test_type': suite.test_type.value,
                'duration': suite_duration,
                'total_tests': total_tests,
                'passed_tests': passed_tests,
                'success_rate': (passed_tests / max(total_tests, 1)) * 100,
                'tests': test_results
            }
            
        except Exception as e:
            logger.error(f"Test suite {suite.suite_name} execution failed: {e}")
            return {'error': str(e), 'tests': []}
    
    async def _run_single_test(self, test_func: Callable, suite: TestSuite) -> TestResult:
        """Run a single test function"""
        test_name = test_func.__name__
        test_id = f"{suite.suite_id}_{test_name}_{int(time.time())}"
        
        result = TestResult(
            test_id=test_id,
            test_name=test_name,
            test_type=suite.test_type,
            status=TestStatus.RUNNING,
            start_time=datetime.now(timezone.utc)
        )
        
        try:
            # Execute test with timeout
            await asyncio.wait_for(
                test_func(result),
                timeout=suite.timeout_seconds
            )
            
            # Mark as passed if no exceptions
            result.status = TestStatus.PASSED
            result.success = True
            
        except asyncio.TimeoutError:
            result.status = TestStatus.FAILED
            result.error_message = f"Test timed out after {suite.timeout_seconds} seconds"
            result.success = False
            
        except AssertionError as e:
            result.status = TestStatus.FAILED
            result.error_message = str(e)
            result.success = False
            result.assertions_failed += 1
            
        except Exception as e:
            result.status = TestStatus.ERROR
            result.error_message = str(e)
            result.stack_trace = traceback.format_exc()
            result.success = False
            
        finally:
            result.end_time = datetime.now(timezone.utc)
            result.duration_seconds = (result.end_time - result.start_time).total_seconds()
            
            # Store result
            self.test_results[test_id] = result
            self.test_history[test_name].append(result)
            
            # Update metrics
            self.validation_metrics['total_tests_run'] += 1
            if result.success:
                self.validation_metrics['tests_passed'] += 1
            else:
                self.validation_metrics['tests_failed'] += 1
                if suite.priority == TestPriority.CRITICAL:
                    self.validation_metrics['critical_failures'] += 1
        
        return result
    
    def assert_true(self, condition: bool, message: str, result: TestResult):
        """Test assertion helper"""
        if condition:
            result.assertions_passed += 1
        else:
            result.assertions_failed += 1
            raise AssertionError(message)
    
    def assert_equals(self, expected: Any, actual: Any, message: str, result: TestResult):
        """Test equality assertion helper"""
        if expected == actual:
            result.assertions_passed += 1
        else:
            result.assertions_failed += 1
            raise AssertionError(f"{message}. Expected: {expected}, Actual: {actual}")
    
    def assert_not_none(self, value: Any, message: str, result: TestResult):
        """Test not None assertion helper"""
        if value is not None:
            result.assertions_passed += 1
        else:
            result.assertions_failed += 1
            raise AssertionError(message)
    
    # Unit Test Implementations
    def _generate_test_report(self, results: Dict[str, Any], start_time: datetime, end_time: datetime) -> Dict[str, Any]:
        """Generate test report"""
        try:
            total_duration = (end_time - start_time).total_seconds()
            
            # Calculate overall metrics
            total_tests = sum(suite_result.get('total_tests', 0) for suite_result in results.values() if isinstance(suite_result, dict))
            passed_tests = sum(suite_result.get('passed_tests', 0) for suite_result in results.values() if isinstance(suite_result, dict))
            success_rate = (passed_tests / max(total_tests, 1)) * 100
            
            # Performance metrics
            performance_metrics = {}
            for suite_result in results.values():
                if isinstance(suite_result, dict) and 'tests' in suite_result:
                    for test in suite_result['tests']:
                        if isinstance(test, TestResult):
                            performance_metrics.update(test.performance_metrics)
            
            # Update validation metrics
            self.validation_metrics['success_rate'] = success_rate
            if total_tests > 0:
                self.validation_metrics['average_test_duration'] = total_duration / total_tests
            
            report = {
                'summary': {
                    'test_run_id': f"run_{int(time.time())}",
                    'start_time': start_time.isoformat(),
                    'end_time': end_time.isoformat(),
                    'total_duration': total_duration,
                    'total_tests': total_tests,
                    'passed_tests': passed_tests,
                    'failed_tests': total_tests - passed_tests,
                    'success_rate': success_rate,
                    'test_suites_run': len(results)
                },
                'suite_results': results,
                'performance_metrics': performance_metrics,
                'validation_metrics': self.validation_metrics,
                'environment': {
                    'timestamp': datetime.now(timezone.utc).isoformat(),
                    'test_config': self.test_config
                }
            }
            
            return report
            
        except Exception as e:
            logger.error(f"Failed to generate test report: {e}")
            return {'error': str(e)}
    
    def get_test_metrics(self) -> Dict[str, Any]:
        """Get current test and validation metrics"""
        return {
            **self.validation_metrics,
            'total_test_suites': len(self.test_suites),
            'test_history_size': sum(len(history) for history in self.test_history.values()),
            'recent_test_runs': len([r for r in self.test_results.values() 
                                   if (datetime.now(timezone.utc) - r.start_time).days < 1])
        }
    
    # Production Validation Test Implementations
    
    async def cleanup(self):
        """Cleanup testing resources"""
        try:
            self.test_results.clear()
            self.test_history.clear()
            self.running_tests.clear()
            self.test_fixtures.clear()
            logger.info("✅ Platform Test Runner cleaned up successfully")
        except Exception as e:
            logger.error(f"Error during test suite cleanup: {e}")


# Global test suite instance
test_suite = PlatformTestRunner()


async def initialize_test_suite(orchestrator=None, scheduler=None, predictor=None, graph_evolution=None) -> bool:
    """Initialize the test suite"""
    try:
        global test_suite
        test_suite = PlatformTestRunner(orchestrator, scheduler, predictor, graph_evolution)
        logger.info("✅ Platform Test Runner initialized successfully")
        return True
    except Exception as e:
        logger.error(f"Failed to initialize test suite: {e}")
        return False


def get_test_suite() -> PlatformTestRunner:
    """Get the global test suite instance"""
    return test_suite
