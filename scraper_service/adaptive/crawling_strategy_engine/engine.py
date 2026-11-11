"""
Crawling Strategy Engine

Intelligent crawling strategy selection and execution using full crawl4ai capabilities.
Implements adaptive strategies based on site analysis and real-time performance feedback.
"""

from typing import Any, Dict, List, Optional
from enum import Enum

import structlog

logger = structlog.get_logger(__name__)
from .scripts import ScriptsMixin
from .selection import SelectionMixin
from .execution import ExecutionMixin


class CrawlingStrategy(Enum):
    BASIC = "basic"
    JAVASCRIPT_ENABLED = "javascript_enabled"
    JS_WITH_INTERACTION = "js_with_interaction"
    ADAPTIVE_EXTRACTION = "adaptive_extraction"
    AGGRESSIVE_CRAWLING = "aggressive_crawling"
    CONSERVATIVE_CRAWLING = "conservative_crawling"


class CrawlingStrategyError(Exception):
    """Exception raised when a crawling strategy fails.

    This exception is raised when the primary crawling strategy fails after
    all retry attempts, providing detailed error information for debugging
    and handling upstream.
    """

    def __init__(self, message: str, strategy: Optional[str] = None, url: Optional[str] = None, errors: Optional[List[str]] = None):
        super().__init__(message)
        self.strategy = strategy
        self.url = url
        self.errors = errors or []


class CrawlingStrategyEngine(ScriptsMixin, SelectionMixin, ExecutionMixin):
    """Advanced crawling strategy engine with adaptive capabilities"""

    def __init__(self, site_analyzer=None, pattern_learning=None):
        self.site_analyzer = site_analyzer
        self.pattern_learning = pattern_learning
        self.strategy_performance = {}
        self.active_strategies = {}
        self.fallback_chains = {}
        self.strategy_configs = self._initialize_strategy_configs()
        self.performance_metrics = {
            'strategies_executed': 0,
            'successful_extractions': 0,
            'failed_extractions': 0,
            'fallbacks_triggered': 0,
            'average_response_time': 0,
            'total_response_time': 0
        }

    def _initialize_strategy_configs(self) -> Dict[str, Dict[str, Any]]:
        """Initialize configuration for each crawling strategy"""
        return {
            CrawlingStrategy.BASIC.value: {
                'js_enabled': False,
                'wait_for_render': False,
                'interaction_required': False,
                'timeout_ms': 30000,
                'retry_attempts': 2,
                'delay_between_requests': 1.0,
                'user_agent_rotation': False,
                'proxy_rotation': False,
                'session_persistence': False,
                'cache_enabled': True,
                'extract_links': True,
                'extract_media': False,
                'word_count_threshold': 10,
                'css_selector': None,
                'wait_for': None,
                'js_code': None,
                'bypass_cache': False,
                'extraction_strategy': 'NoExtractionStrategy',
                'chunking_strategy': 'RegexChunking',
                'success_criteria': {
                    'min_content_length': 100,
                    'required_elements': []
                }
            },
            CrawlingStrategy.JAVASCRIPT_ENABLED.value: {
                'js_enabled': True,
                'wait_for_render': True,
                'interaction_required': False,
                'timeout_ms': 60000,
                'retry_attempts': 3,
                'delay_between_requests': 2.0,
                'user_agent_rotation': False,
                'proxy_rotation': False,
                'session_persistence': True,
                'cache_enabled': True,
                'extract_links': True,
                'extract_media': True,
                'word_count_threshold': 50,
                'css_selector': None,
                'wait_for': 'domcontentloaded',
                'js_code': 'await new Promise(resolve => setTimeout(resolve, 3000));',
                'bypass_cache': False,
                'extraction_strategy': 'LLMExtractionStrategy',
                'chunking_strategy': 'RegexChunking',
                'delay_before_return_html': 3000,
                'success_criteria': {
                    'min_content_length': 500,
                    'required_elements': ['body']
                }
            },
            CrawlingStrategy.JS_WITH_INTERACTION.value: {
                'js_enabled': True,
                'wait_for_render': True,
                'interaction_required': True,
                'timeout_ms': 120000,
                'retry_attempts': 3,
                'delay_between_requests': 3.0,
                'user_agent_rotation': True,
                'proxy_rotation': False,
                'session_persistence': True,
                'cache_enabled': False,
                'extract_links': True,
                'extract_media': True,
                'word_count_threshold': 100,
                'css_selector': None,
                'wait_for': 'networkidle',
                'js_code': self._get_interaction_script(),
                'bypass_cache': True,
                'extraction_strategy': 'LLMExtractionStrategy',
                'chunking_strategy': 'RegexChunking',
                'delay_before_return_html': 5000,
                'success_criteria': {
                    'min_content_length': 1000,
                    'required_elements': ['body'],
                    'interaction_success': True
                }
            },
            CrawlingStrategy.ADAPTIVE_EXTRACTION.value: {
                'js_enabled': True,
                'wait_for_render': True,
                'interaction_required': False,
                'timeout_ms': 90000,
                'retry_attempts': 4,
                'delay_between_requests': 1.5,
                'user_agent_rotation': True,
                'proxy_rotation': False,
                'session_persistence': True,
                'cache_enabled': True,
                'extract_links': True,
                'extract_media': True,
                'word_count_threshold': 75,
                'css_selector': None,
                'wait_for': 'domcontentloaded',
                'js_code': self._get_adaptive_script(),
                'bypass_cache': False,
                'extraction_strategy': 'LLMExtractionStrategy',
                'chunking_strategy': 'RegexChunking',
                'delay_before_return_html': 4000,
                'success_criteria': {
                    'min_content_length': 750,
                    'required_elements': ['body'],
                    'data_extraction_success': True
                }
            },
            CrawlingStrategy.AGGRESSIVE_CRAWLING.value: {
                'js_enabled': True,
                'wait_for_render': True,
                'interaction_required': True,
                'timeout_ms': 180000,
                'retry_attempts': 5,
                'delay_between_requests': 0.5,
                'user_agent_rotation': True,
                'proxy_rotation': True,
                'session_persistence': True,
                'cache_enabled': False,
                'extract_links': True,
                'extract_media': True,
                'word_count_threshold': 200,
                'css_selector': None,
                'wait_for': 'networkidle',
                'js_code': self._get_aggressive_script(),
                'bypass_cache': True,
                'extraction_strategy': 'LLMExtractionStrategy',
                'chunking_strategy': 'RegexChunking',
                'delay_before_return_html': 8000,
                'success_criteria': {
                    'min_content_length': 2000,
                    'required_elements': ['body'],
                    'comprehensive_extraction': True
                }
            },
            CrawlingStrategy.CONSERVATIVE_CRAWLING.value: {
                'js_enabled': False,
                'wait_for_render': False,
                'interaction_required': False,
                'timeout_ms': 15000,
                'retry_attempts': 1,
                'delay_between_requests': 3.0,
                'user_agent_rotation': False,
                'proxy_rotation': False,
                'session_persistence': False,
                'cache_enabled': True,
                'extract_links': False,
                'extract_media': False,
                'word_count_threshold': 5,
                'css_selector': None,
                'wait_for': None,
                'js_code': None,
                'bypass_cache': False,
                'extraction_strategy': 'NoExtractionStrategy',
                'chunking_strategy': 'RegexChunking',
                'success_criteria': {
                    'min_content_length': 50,
                    'required_elements': []
                }
            }
        }
