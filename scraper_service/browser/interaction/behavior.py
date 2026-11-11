"""Behavior config initialization, delays, scroll positions, parallelize, metrics."""

import asyncio
import random
import time
from datetime import datetime, timezone
from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
from models.protocols import BrowserPage

from .models import InteractionResult, InteractionType


class BehaviorMixin:
    def _initialize_human_behavior(self) -> Dict[str, Any]:
        """Initialize human-like behavior patterns"""
        return {
            'mouse_movement': {
                'speed_variance': (0.5, 2.0),  # Speed multiplier range
                'curve_control_points': 3,  # Bezier curve control points
                'overshoot_probability': 0.1,  # Chance to overshoot target
                'jitter_amplitude': 2  # Pixels of random jitter
            },
            'typing': {
                'base_delay_ms': 100,
                'variance_ms': 50,
                'typo_probability': 0.02,
                'correction_probability': 0.8,
                'burst_typing_probability': 0.3
            },
            'scrolling': {
                'smooth_duration_ms': 500,
                'pause_probability': 0.2,
                'pause_duration_ms': (500, 2000),
                'overscan_pixels': 100,
                'reading_pattern': True
            },
            'clicking': {
                'pre_click_hover_ms': (100, 300),
                'post_click_delay_ms': (200, 500),
                'double_click_threshold_ms': 500,
                'miss_click_probability': 0.01
            },
            'general': {
                'action_delay_ms': (500, 2000),
                'micro_pause_ms': (50, 150),
                'think_time_ms': (1000, 3000),
                'fatigue_factor': 1.0  # Increases over time
            }
        }

    def _initialize_selector_strategies(self) -> List[Dict[str, Any]]:
        """Initialize multiple selector strategies for element finding"""
        return [
            {
                'name': 'id',
                'pattern': r'#[\w-]+',
                'generator': lambda element: f"#{element.get('id')}" if element.get('id') else None
            },
            {
                'name': 'class',
                'pattern': r'\.[\w-]+',
                'generator': lambda element: f".{element.get('class')[0]}" if element.get('class') else None
            },
            {
                'name': 'data_attribute',
                'pattern': r'\[data-[\w-]+=["\']\w+["\']\]',
                'generator': lambda element: self._generate_data_selector(element)
            },
            {
                'name': 'aria',
                'pattern': r'\[aria-[\w-]+=["\']\w+["\']\]',
                'generator': lambda element: self._generate_aria_selector(element)
            },
            {
                'name': 'text_content',
                'pattern': r':contains\(.+\)',
                'generator': lambda element: f":contains('{element.get('text', '')[:20]}')"
            },
            {
                'name': 'xpath',
                'pattern': r'//[\w\[\]/@=\'"]+',
                'generator': lambda element: self._generate_xpath(element)
            },
            {
                'name': 'css_complex',
                'pattern': r'[\w\s>+~\[\]:]+',
                'generator': lambda element: self._generate_complex_css(element)
            }
        ]

    async def execute_interaction_chain(
        self,
        page: BrowserPage,
        interactions: List[Dict[str, Any]],
        parallel: bool = False
    ) -> List[InteractionResult]:
        """Execute a chain of interactions"""
        results = []
        start_time = time.time()

        try:
            if parallel and self._can_parallelize(interactions):
                # Execute suitable interactions in parallel
                tasks = []
                for interaction in interactions:
                    task = asyncio.create_task(
                        self._execute_single_interaction(page, interaction)
                    )
                    tasks.append(task)

                results = await asyncio.gather(*tasks, return_exceptions=True)

            else:
                # Execute sequentially
                for i, interaction in enumerate(interactions):
                    # Add human-like delays between actions
                    if i > 0:
                        delay = self._calculate_human_delay('action_delay_ms')
                        await asyncio.sleep(delay / 1000)

                    result = await self._execute_single_interaction(page, interaction)
                    results.append(result)

                    # Break chain on critical failure
                    if not result.success and interaction.get('required', False):
                        logger.error(f"Required interaction failed: {interaction}")
                        break

            # Update metrics
            duration = (time.time() - start_time) * 1000
            self._update_metrics(results, duration)

            return results

        except Exception as e:
            logger.error(f"Failed to execute interaction chain: {e}")
            return [InteractionResult(
                success=False,
                interaction_type=InteractionType.EXECUTE_JS,
                error=str(e)
            )]

    async def _execute_single_interaction(
        self,
        page: BrowserPage,
        interaction: Dict[str, Any]
    ) -> InteractionResult:
        """Execute a single interaction"""
        start_time = time.time()
        interaction_type = InteractionType(interaction.get('type', 'click'))

        try:
            result = None

            if interaction_type == InteractionType.CLICK:
                result = await self._handle_click(page, interaction)
            elif interaction_type == InteractionType.SCROLL:
                result = await self._handle_scroll(page, interaction)
            elif interaction_type == InteractionType.HOVER:
                result = await self._handle_hover(page, interaction)
            elif interaction_type == InteractionType.TYPE:
                result = await self._handle_type(page, interaction)
            elif interaction_type == InteractionType.SELECT:
                result = await self._handle_select(page, interaction)
            elif interaction_type == InteractionType.WAIT:
                result = await self._handle_wait(page, interaction)
            elif interaction_type == InteractionType.EXECUTE_JS:
                result = await self._handle_execute_js(page, interaction)
            elif interaction_type == InteractionType.DRAG:
                result = await self._handle_drag(page, interaction)
            elif interaction_type == InteractionType.SCREENSHOT:
                result = await self._handle_screenshot(page, interaction)
            elif interaction_type == InteractionType.EXTRACT:
                result = await self._handle_extract(page, interaction)
            else:
                raise ValueError(f"Unknown interaction type: {interaction_type}")

            # Record interaction
            duration_ms = (time.time() - start_time) * 1000
            result.duration_ms = duration_ms

            self.interaction_history.append({
                'timestamp': datetime.now(timezone.utc).isoformat(),
                'type': interaction_type.value,
                'success': result.success,
                'duration_ms': duration_ms
            })

            # Update type-specific metrics
            self.performance_metrics['interactions_by_type'][interaction_type.value] += 1

            return result

        except Exception as e:
            logger.error(f"Failed to execute {interaction_type.value}: {e}")
            return InteractionResult(
                success=False,
                interaction_type=interaction_type,
                error=str(e),
                duration_ms=(time.time() - start_time) * 1000
            )

    def _calculate_human_delay(self, delay_type: str) -> float:
        """Calculate human-like delay"""
        config = self.human_behavior_config

        if delay_type in config['general']:
            delay_range = config['general'][delay_type]
        elif delay_type in config['clicking']:
            delay_range = config['clicking'][delay_type]
        elif delay_type in config['scrolling']:
            delay_range = config['scrolling'][delay_type]
        else:
            delay_range = (100, 500)

        if isinstance(delay_range, tuple):
            return random.uniform(delay_range[0], delay_range[1])
        else:
            return delay_range

    def _generate_scroll_positions(self, start: float, end: float, steps: int) -> List[float]:
        """Generate human-like scroll positions"""
        positions = []

        for i in range(steps):
            # Use easing function for natural movement
            t = (i + 1) / steps
            # Ease-in-out cubic
            if t < 0.5:
                eased_t = 4 * t * t * t
            else:
                eased_t = 1 - pow(-2 * t + 2, 3) / 2

            position = start + (end - start) * eased_t
            # Add slight randomization
            position += random.uniform(-20, 20)
            positions.append(max(0, position))

        return positions

    def _can_parallelize(self, interactions: List[Dict[str, Any]]) -> bool:
        """Check if interactions can be parallelized"""
        # Can't parallelize if any interaction depends on previous
        parallelizable_types = [
            InteractionType.SCREENSHOT,
            InteractionType.EXTRACT,
            InteractionType.EXECUTE_JS
        ]

        for interaction in interactions:
            itype = InteractionType(interaction.get('type', 'click'))
            if itype not in parallelizable_types:
                return False
            if interaction.get('depends_on'):
                return False

        return True

    def _update_metrics(self, results: List[InteractionResult], total_duration: float) -> None:
        """Update performance metrics"""
        successful = sum(1 for r in results if r.success)
        failed = len(results) - successful

        self.performance_metrics['total_interactions'] += len(results)
        self.performance_metrics['successful_interactions'] += successful
        self.performance_metrics['failed_interactions'] += failed

        # Update average time
        current_avg = self.performance_metrics['avg_interaction_time_ms']
        total_count = self.performance_metrics['total_interactions']

        if total_count > 0:
            new_avg = ((current_avg * (total_count - len(results))) + total_duration) / total_count
            self.performance_metrics['avg_interaction_time_ms'] = new_avg

    def get_metrics(self) -> Dict[str, Any]:
        """Get interaction engine metrics"""
        return {
            **self.performance_metrics,
            'success_rate': (
                self.performance_metrics['successful_interactions'] /
                max(1, self.performance_metrics['total_interactions'])
            ),
            'history_size': len(self.interaction_history),
            'cache_size': len(self.element_cache)
        }
