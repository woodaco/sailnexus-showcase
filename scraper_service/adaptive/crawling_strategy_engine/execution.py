"""Strategy execution, validation, fallback retry, and performance reporting.

Mixin for CrawlingStrategyEngine. Behavior unchanged.
"""

import time
from typing import Any, Dict, List, Optional

import structlog

logger = structlog.get_logger(__name__)
class ExecutionMixin:
    """Mixin: execute_strategy, fallback retry, and performance reports."""

    async def execute_strategy(
        self,
        url: str,
        strategy_config: Dict[str, Any],
        crawler_session: Any = None
    ) -> Dict[str, Any]:
        """Execute crawling strategy with the given configuration"""
        start_time = time.time()
        execution_result = {
            'url': url,
            'strategy': strategy_config.get('strategy', 'unknown'),
            'success': False,
            'content': None,
            'metadata': {},
            'performance': {},
            'errors': []
        }

        try:
            logger.info(f"Executing strategy {strategy_config.get('strategy')} for {url}")

            # Record strategy execution
            self.performance_metrics['strategies_executed'] += 1

            # Prepare crawl4ai parameters
            crawl_params = self._prepare_crawl_params(strategy_config)

            # Execute crawling based on strategy
            if not crawler_session:
                logger.error("No crawler session provided")
                execution_result['errors'].append("No crawler session available")
                return execution_result

            # Execute the crawl
            crawl_result = await self._execute_crawl_with_params(crawler_session, url, crawl_params)

            if crawl_result:
                # Validate success criteria
                success_validation = self._validate_success_criteria(
                    crawl_result,
                    strategy_config.get('success_criteria', {})
                )

                execution_result.update({
                    'success': success_validation['success'],
                    'content': crawl_result,
                    'metadata': {
                        'strategy_used': strategy_config.get('strategy'),
                        'crawl_params': crawl_params,
                        'validation_results': success_validation
                    }
                })

                if success_validation['success']:
                    self.performance_metrics['successful_extractions'] += 1
                else:
                    self.performance_metrics['failed_extractions'] += 1
                    execution_result['errors'].extend(success_validation.get('failures', []))

            else:
                execution_result['errors'].append("Crawl returned no result")
                self.performance_metrics['failed_extractions'] += 1

            # Record performance
            execution_time = time.time() - start_time
            execution_result['performance'] = {
                'execution_time_seconds': execution_time,
                'strategy': strategy_config.get('strategy'),
                'timeout_ms': crawl_params.get('page_timeout', 30000)
            }

            self.performance_metrics['total_response_time'] += execution_time
            self.performance_metrics['average_response_time'] = (
                self.performance_metrics['total_response_time'] /
                self.performance_metrics['strategies_executed']
            )

            # Update strategy performance tracking
            self._update_strategy_performance(strategy_config.get('strategy'), execution_result)

            logger.info(f"Strategy execution completed in {execution_time:.2f}s, success: {execution_result['success']}")

        except Exception as e:
            execution_result['errors'].append(f"Strategy execution failed: {e}")
            execution_result['performance']['execution_time_seconds'] = time.time() - start_time
            self.performance_metrics['failed_extractions'] += 1
            logger.error(f"Strategy execution failed for {url}: {e}")

        return execution_result

    def _prepare_crawl_params(self, strategy_config: Dict[str, Any]) -> Dict[str, Any]:
        """Prepare crawl4ai parameters from strategy configuration"""
        params = {}

        # Map strategy config to crawl4ai parameters
        config_mapping = {
            'word_count_threshold': 'word_count_threshold',
            'extraction_strategy': 'extraction_strategy',
            'chunking_strategy': 'chunking_strategy',
            'bypass_cache': 'bypass_cache',
            'css_selector': 'css_selector',
            'wait_for': 'wait_for',
            'js_code': 'js_code',
            'delay_before_return_html': 'delay_before_return_html'
        }

        for config_key, param_key in config_mapping.items():
            if config_key in strategy_config and strategy_config[config_key] is not None:
                params[param_key] = strategy_config[config_key]

        # Set browser configuration
        if strategy_config.get('js_enabled', False):
            params['headless'] = False  # May need to be False for JS execution

        # Set timeouts
        params['page_timeout'] = strategy_config.get('timeout_ms', 30000)
        params['navigation_timeout'] = strategy_config.get('timeout_ms', 30000)

        # Set user agent if rotation enabled
        if strategy_config.get('user_agent_rotation', False):
            params['user_agent'] = self._get_random_user_agent()

        return params

    async def _execute_crawl_with_params(self, crawler_session: Any, url: str, params: Dict[str, Any]) -> Any:
        """Execute crawl with the prepared parameters"""
        try:
            # This would interface with your actual crawler session
            # For now, we'll assume it returns a crawl result
            # In actual implementation, this would call:
            # result = await crawler_session.arun(url=url, **params)

            logger.info(f"Executing crawl with params: {list(params.keys())}")

            # Placeholder for actual crawl execution
            # This should be replaced with actual crawl4ai session call
            if hasattr(crawler_session, 'arun'):
                result = await crawler_session.arun(url=url, **params)
                return result
            else:
                logger.warning("Crawler session does not have arun method")
                return None

        except Exception as e:
            logger.error(f"Crawl execution failed: {e}")
            return None

    def _validate_success_criteria(self, crawl_result: Any, success_criteria: Dict[str, Any]) -> Dict[str, Any]:
        """Validate if crawl meets success criteria"""
        validation = {
            'success': True,
            'failures': [],
            'checks_performed': []
        }

        try:
            # Check minimum content length
            min_length = success_criteria.get('min_content_length', 0)
            if min_length > 0:
                validation['checks_performed'].append('content_length')

                content_length = 0
                if hasattr(crawl_result, 'markdown') and crawl_result.markdown:
                    content_length = len(crawl_result.markdown)
                elif hasattr(crawl_result, 'cleaned_html') and crawl_result.cleaned_html:
                    content_length = len(crawl_result.cleaned_html)

                if content_length < min_length:
                    validation['success'] = False
                    validation['failures'].append(f"Content too short: {content_length} < {min_length}")

            # Check required elements
            required_elements = success_criteria.get('required_elements', [])
            if required_elements:
                validation['checks_performed'].append('required_elements')

                content = ""
                if hasattr(crawl_result, 'html') and crawl_result.html:
                    content = crawl_result.html

                for element in required_elements:
                    if element not in content.lower():
                        validation['success'] = False
                        validation['failures'].append(f"Required element missing: {element}")

            # Check for interaction success (if applicable)
            if success_criteria.get('interaction_success', False):
                validation['checks_performed'].append('interaction_success')
            # This would check if interactions were successful
            # Implementation depends on how interaction results are tracked

            # Check data extraction success
            if success_criteria.get('data_extraction_success', False):
                validation['checks_performed'].append('data_extraction_success')
        # This would validate if meaningful data was extracted
        # Could check for structured data, pricing info, etc.

        except Exception as e:
            validation['success'] = False
            validation['failures'].append(f"Validation error: {e}")

        return validation

    def _update_strategy_performance(self, strategy: str, execution_result: Dict[str, Any]):
        """Update performance tracking for strategy"""
        if strategy not in self.strategy_performance:
            self.strategy_performance[strategy] = {
                'total_executions': 0,
                'successful_executions': 0,
                'total_time': 0,
                'average_time': 0,
                'success_rate': 0
            }

        perf = self.strategy_performance[strategy]
        perf['total_executions'] += 1

        if execution_result['success']:
            perf['successful_executions'] += 1

        exec_time = execution_result.get('performance', {}).get('execution_time_seconds', 0)
        perf['total_time'] += exec_time
        perf['average_time'] = perf['total_time'] / perf['total_executions']
        perf['success_rate'] = perf['successful_executions'] / perf['total_executions']

    async def execute_with_fallback(
        self,
        url: str,
        site_analysis: Optional[Dict[str, Any]] = None,
        crawler_session: Any = None,
        max_attempts: int = 3
    ) -> Dict[str, Any]:
        """Execute crawling with the primary strategy only.

        This method executes the optimal strategy for the given URL. If the primary
        strategy fails, it raises an exception with detailed error information rather
        than silently falling back to alternative strategies.

        Args:
        url: The URL to crawl
        site_analysis: Optional site analysis data
        crawler_session: Optional crawler session to use
        max_attempts: Number of retry attempts for the SAME strategy (not fallbacks)

        Returns:
        Dict containing the execution result on success

        Raises:
        CrawlingStrategyError: If the primary strategy fails after all retry attempts
        """
        from .engine import CrawlingStrategyError
        # Select the optimal strategy for this URL
        strategy_selection = await self.select_optimal_strategy(url, site_analysis, [])
        strategy_name = strategy_selection.get('strategy', 'unknown')

        last_error: Optional[str] = None
        last_errors: List[str] = []

        # Retry the SAME strategy, not different fallback strategies
        for attempt_num in range(max_attempts):
            try:
                # Execute strategy
                execution_result = await self.execute_strategy(
                    url,
                    {**strategy_selection, 'strategy': strategy_name},
                    crawler_session
                )

                # If successful, return result
                if execution_result['success']:
                    return {
                        'final_result': execution_result,
                        'attempts': [execution_result],
                        'total_attempts': attempt_num + 1,
                        'success': True,
                        'strategy_used': strategy_name
                    }

                # Collect errors from failed attempt
                attempt_errors = execution_result.get('errors', ['Unknown error'])
                last_errors.extend(attempt_errors)
                last_error = attempt_errors[0] if attempt_errors else 'Strategy execution returned failure'

                logger.warning(
                    f"Strategy '{strategy_name}' attempt {attempt_num + 1}/{max_attempts} "
                    f"failed for {url}: {last_error}"
                )

            except Exception as e:
                last_error = str(e)
                last_errors.append(last_error)
                logger.error(
                    f"Strategy '{strategy_name}' attempt {attempt_num + 1}/{max_attempts} "
                    f"raised exception for {url}: {e}"
                )

        # All retry attempts for the primary strategy failed - raise exception
        error_summary = "; ".join(last_errors[-3:]) if last_errors else "No error details available"
        raise CrawlingStrategyError(
            f"Primary crawling strategy '{strategy_name}' failed for URL '{url}' "
            f"after {max_attempts} attempts. Errors: {error_summary}"
        )

    def get_strategy_performance_report(self) -> Dict[str, Any]:
        """Get performance report for all strategies"""
        return {
            'overall_metrics': self.performance_metrics,
            'strategy_performance': self.strategy_performance,
            'best_performing_strategy': self._get_best_performing_strategy(),
            'recommendations': self._generate_performance_recommendations()
        }

    def _get_best_performing_strategy(self) -> Optional[str]:
        """Get the best performing strategy based on success rate and speed"""
        if not self.strategy_performance:
            return None

        best_strategy = None
        best_score = 0

        for strategy, perf in self.strategy_performance.items():
            if perf['total_executions'] >= 3:  # Only consider strategies with enough data
                # Weighted score: 70% success rate, 30% speed (inverse of time)
                speed_score = 1 / (perf['average_time'] + 1)  # Avoid division by zero
                combined_score = perf['success_rate'] * 0.7 + speed_score * 0.3

                if combined_score > best_score:
                    best_score = combined_score
                    best_strategy = strategy

        return best_strategy

    def _generate_performance_recommendations(self) -> List[str]:
        """Generate recommendations based on performance analysis"""
        recommendations = []

        # Overall performance
        total_executions = self.performance_metrics['strategies_executed']
        if total_executions > 0:
            overall_success_rate = self.performance_metrics['successful_extractions'] / total_executions

            if overall_success_rate < 0.6:
                recommendations.append("Overall success rate is low - consider reviewing site analysis quality")

            if self.performance_metrics['fallbacks_triggered'] > total_executions * 0.5:
                recommendations.append("High fallback rate - primary strategy selection may need improvement")

            if self.performance_metrics['average_response_time'] > 30:
                recommendations.append("High average response time - consider optimizing timeout settings")

        # Strategy-specific recommendations
        best_strategy = self._get_best_performing_strategy()
        if best_strategy:
            recommendations.append(f"Consider using {best_strategy} as default strategy for similar sites")

        if not self.strategy_performance:
            recommendations.append("No performance data available - execute more crawling sessions for insights")

        return recommendations
