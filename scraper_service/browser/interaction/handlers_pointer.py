"""Pointer-related handlers: click, scroll (smooth/incremental/lazy/infinite), hover, drag."""

import asyncio
import random
from typing import Any, Dict, List, Tuple

import structlog

logger = structlog.get_logger(__name__)
from models.protocols import BrowserPage

from .models import InteractionResult, InteractionType, ScrollStrategy


class PointerHandlersMixin:
    async def _handle_click(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle click interaction with human-like behavior"""
        try:
            selector = interaction.get('selector')
            if not selector:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.CLICK,
                    error="No selector provided"
                )

            # Find element with multiple strategies
            element = await self._find_element_robust(page, selector)
            if not element:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.CLICK,
                    error=f"Element not found: {selector}"
                )

            # Human-like pre-click behavior
            hover_delay = self._calculate_human_delay('pre_click_hover_ms')
            await element.hover()
            await asyncio.sleep(hover_delay / 1000)

            # Simulate occasional miss-clicks
            if random.random() < self.human_behavior_config['clicking']['miss_click_probability']:
                # Click slightly off target
                box = await element.bounding_box()
                if box:
                    offset_x = random.randint(-5, 5)
                    offset_y = random.randint(-5, 5)
                    await page.mouse.click(
                        box['x'] + box['width'] / 2 + offset_x,
                        box['y'] + box['height'] / 2 + offset_y
                    )
                    await asyncio.sleep(0.5)

            # Actual click
            click_options = {
                'button': interaction.get('button', 'left'),
                'click_count': interaction.get('count', 1),
                'delay': self._calculate_human_delay('micro_pause_ms')
            }

            await element.click(**click_options)

            # Post-click delay
            post_delay = self._calculate_human_delay('post_click_delay_ms')
            await asyncio.sleep(post_delay / 1000)

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.CLICK,
                data={'selector': selector, 'clicked': True}
            )

        except Exception as e:
            logger.error(f"Click interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.CLICK,
                error=str(e)
            )

    async def _handle_scroll(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle scroll interaction with various strategies"""
        try:
            strategy = ScrollStrategy(interaction.get('strategy', 'smooth'))
            target = interaction.get('target', 'bottom')

            current_position = await page.evaluate('window.pageYOffset')
            page_height = await page.evaluate('document.body.scrollHeight')
            viewport_height = await page.evaluate('window.innerHeight')

            if strategy == ScrollStrategy.INFINITE:
                # Handle infinite scroll
                return await self._handle_infinite_scroll(page, interaction)

            elif strategy == ScrollStrategy.LAZY_LOAD:
                # Handle lazy loading scroll
                return await self._handle_lazy_load_scroll(page, interaction)

            elif strategy == ScrollStrategy.INCREMENTAL:
                # Incremental human-like scrolling
                if target == 'bottom':
                    target_position = page_height - viewport_height
                elif target == 'top':
                    target_position = 0
                elif isinstance(target, (int, float)):
                    target_position = target
                else:
                    target_position = page_height / 2

                # Scroll in increments
                steps = random.randint(3, 7)
                positions = self._generate_scroll_positions(
                    current_position, target_position, steps
                )

                for position in positions:
                    await page.evaluate(f'window.scrollTo(0, {position})')

                    # Random pauses while "reading"
                    if random.random() < self.human_behavior_config['scrolling']['pause_probability']:
                        pause = self._calculate_human_delay('pause_duration_ms')
                        await asyncio.sleep(pause / 1000)
                    else:
                        await asyncio.sleep(random.uniform(0.1, 0.3))

                # Overscan and return
                if self.human_behavior_config['scrolling']['overscan_pixels'] > 0:
                    overscan = random.randint(0, self.human_behavior_config['scrolling']['overscan_pixels'])
                    await page.evaluate(f'window.scrollBy(0, {overscan})')
                    await asyncio.sleep(0.2)
                    await page.evaluate(f'window.scrollBy(0, -{overscan})')

            else:
                # Simple smooth scroll
                if target == 'bottom':
                    await page.evaluate('window.scrollTo({top: document.body.scrollHeight, behavior: "smooth"})')
                elif target == 'top':
                    await page.evaluate('window.scrollTo({top: 0, behavior: "smooth"})')
                elif isinstance(target, (int, float)):
                    await page.evaluate(f'window.scrollTo({{top: {target}, behavior: "smooth"}})')

                await asyncio.sleep(0.5)

            final_position = await page.evaluate('window.pageYOffset')

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.SCROLL,
                data={
                    'initial_position': current_position,
                    'final_position': final_position,
                    'page_height': page_height
                }
            )

        except Exception as e:
            logger.error(f"Scroll interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.SCROLL,
                error=str(e)
            )

    async def _handle_infinite_scroll(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle infinite scroll to load all content"""
        try:
            max_scrolls = interaction.get('max_scrolls', 50)
            wait_for_content = interaction.get('wait_for_content', 1000)
            content_selector = interaction.get('content_selector', '*')

            scrolls_performed = 0
            last_height = 0
            no_change_count = 0
            all_content = []

            while scrolls_performed < max_scrolls:
                # Get current height
                current_height = await page.evaluate('document.body.scrollHeight')

                if current_height == last_height:
                    no_change_count += 1
                    if no_change_count >= 3:
                        # No new content after 3 attempts
                        break
                else:
                    no_change_count = 0

                # Scroll to bottom
                await page.evaluate('window.scrollTo(0, document.body.scrollHeight)')
                scrolls_performed += 1

                # Wait for new content
                await asyncio.sleep(wait_for_content / 1000)

                # Extract newly loaded content
                if content_selector:
                    new_content = await page.evaluate(f"""
                    Array.from(document.querySelectorAll('{content_selector}')).map(el => {{
                    return {{
                    text: el.textContent,
                    html: el.outerHTML.substring(0, 200),
                    tag: el.tagName
                    }};
                    }})
                    """)
                    all_content.extend(new_content)

                last_height = current_height

                # Add human-like variation
                if random.random() < 0.3:
                    # Occasionally scroll up a bit
                    await page.evaluate(f'window.scrollBy(0, -{random.randint(100, 300)})')
                    await asyncio.sleep(random.uniform(0.5, 1.5))

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.SCROLL,
                data={
                    'scrolls_performed': scrolls_performed,
                    'final_height': last_height,
                    'content_items': len(all_content),
                    'content_sample': all_content[:10] if all_content else []
                }
            )

        except Exception as e:
            logger.error(f"Infinite scroll failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.SCROLL,
                error=str(e)
            )

    async def _handle_lazy_load_scroll(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle lazy loading scroll pattern"""
        try:
            viewport_height = await page.evaluate('window.innerHeight')
            total_height = await page.evaluate('document.body.scrollHeight')

            # Calculate scroll positions to trigger lazy loading
            positions = []
            current = 0
            step = viewport_height * 0.8  # Scroll 80% of viewport at a time

            while current < total_height:
                positions.append(current)
                current += step

            loaded_images = []
            loaded_content = []

            for position in positions:
                await page.evaluate(f'window.scrollTo(0, {position})')

                # Wait for images to load
                await page.wait_for_load_state('networkidle', timeout=5000)

                new_images = await page.evaluate("""
                    Array.from(document.querySelectorAll('img')).filter(img => img.complete).length
                """)

                visible_content = await page.evaluate(f"""
                    const rect = {{top: {position}, bottom: {position + viewport_height}}};
                    Array.from(document.querySelectorAll('*')).filter(el => {{
                        const box = el.getBoundingClientRect();
                        return box.top >= rect.top && box.bottom <= rect.bottom;
                    }}).length
                """)

                loaded_images.append(new_images)
                loaded_content.append(visible_content)

                # Human-like pause
                await asyncio.sleep(random.uniform(0.5, 1.5))

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.SCROLL,
                data={
                    'positions_scrolled': len(positions),
                    'total_images_loaded': max(loaded_images) if loaded_images else 0,
                    'content_chunks': len(loaded_content),
                    'total_height': total_height
                }
            )

        except Exception as e:
            logger.error(f"Lazy load scroll failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.SCROLL,
                error=str(e)
            )

    async def _handle_hover(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle hover interaction"""
        try:
            selector = interaction.get('selector')
            duration = interaction.get('duration', 1000)

            element = await self._find_element_robust(page, selector)
            if not element:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.HOVER,
                    error=f"Element not found: {selector}"
                )

            # Move to element with human-like path
            await self._move_mouse_human_like(page, element)

            # Hover for specified duration
            await asyncio.sleep(duration / 1000)

            hover_effects = await page.evaluate(f"""
                const el = document.querySelector('{selector}');
                ({{
                    hasTooltip: el.hasAttribute('title') || el.hasAttribute('data-tooltip'),
                    hasDropdown: el.querySelector('.dropdown,.menu,.submenu') !== null,
                    computedStyle: window.getComputedStyle(el).cssText.substring(0, 200)
                }})
            """)

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.HOVER,
                data={
                    'selector': selector,
                    'duration': duration,
                    'effects': hover_effects
                }
            )

        except Exception as e:
            logger.error(f"Hover interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.HOVER,
                error=str(e)
            )

    async def _move_mouse_human_like(self, page: BrowserPage, element: Any) -> None:
        """Move mouse to element with human-like path"""
        try:
            box = await element.bounding_box()
            if not box:
                await element.hover()
                return

            # Target position with slight randomization
            target_x = box['x'] + box['width'] / 2 + random.uniform(-5, 5)
            target_y = box['y'] + box['height'] / 2 + random.uniform(-5, 5)

            # Get current mouse position (simulated)
            current_x = random.randint(0, 1920)
            current_y = random.randint(0, 1080)

            # Generate bezier curve control points
            control_points = self._generate_bezier_points(
                (current_x, current_y),
                (target_x, target_y),
                self.human_behavior_config['mouse_movement']['curve_control_points']
            )

            # Move along curve
            steps = random.randint(10, 20)
            for i in range(steps):
                t = i / steps
                x, y = self._bezier_curve(control_points, t)

                # Add jitter
                jitter = self.human_behavior_config['mouse_movement']['jitter_amplitude']
                x += random.uniform(-jitter, jitter)
                y += random.uniform(-jitter, jitter)

                await page.mouse.move(x, y)
                await asyncio.sleep(random.uniform(0.01, 0.03))

            # Final position (may overshoot)
            if random.random() < self.human_behavior_config['mouse_movement']['overshoot_probability']:
                overshoot_x = target_x + random.uniform(5, 15) * random.choice([-1, 1])
                overshoot_y = target_y + random.uniform(5, 15) * random.choice([-1, 1])
                await page.mouse.move(overshoot_x, overshoot_y)
                await asyncio.sleep(0.1)

            # Move to actual target
            await page.mouse.move(target_x, target_y)

        except Exception as e:
            logger.debug(f"Human-like mouse movement failed, using default: {e}")
            await element.hover()

    def _generate_bezier_points(self, start: Tuple[float, float], end: Tuple[float, float], num_control: int) -> List[Tuple[float, float]]:
        """Generate bezier curve control points"""
        points = [start]

        for i in range(num_control):
            # Generate control points between start and end
            t = (i + 1) / (num_control + 1)
            x = start[0] + (end[0] - start[0]) * t + random.uniform(-50, 50)
            y = start[1] + (end[1] - start[1]) * t + random.uniform(-50, 50)
            points.append((x, y))

        points.append(end)
        return points

    def _bezier_curve(self, points: List[Tuple[float, float]], t: float) -> Tuple[float, float]:
        """Calculate point on bezier curve"""
        if len(points) == 1:
            return points[0]

        new_points = []
        for i in range(len(points) - 1):
            x = points[i][0] + (points[i + 1][0] - points[i][0]) * t
            y = points[i][1] + (points[i + 1][1] - points[i][1]) * t
            new_points.append((x, y))

        return self._bezier_curve(new_points, t)

    async def _handle_drag(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle drag and drop interaction"""
        try:
            source_selector = interaction.get('source')
            target_selector = interaction.get('target')

            source = await self._find_element_robust(page, source_selector)
            target = await self._find_element_robust(page, target_selector)

            if not source or not target:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.DRAG,
                    error="Source or target element not found"
                )

            # Get element positions
            source_box = await source.bounding_box()
            target_box = await target.bounding_box()

            if not source_box or not target_box:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.DRAG,
                    error="Could not get element positions"
                )

            # Perform drag with human-like movement
            source_x = source_box['x'] + source_box['width'] / 2
            source_y = source_box['y'] + source_box['height'] / 2
            target_x = target_box['x'] + target_box['width'] / 2
            target_y = target_box['y'] + target_box['height'] / 2

            # Move to source
            await self._move_mouse_human_like(page, source)
            await page.mouse.down()
            await asyncio.sleep(0.1)

            # Drag to target with intermediate points
            steps = 10
            for i in range(1, steps + 1):
                x = source_x + (target_x - source_x) * (i / steps)
                y = source_y + (target_y - source_y) * (i / steps)
                await page.mouse.move(x, y)
                await asyncio.sleep(0.02)

            # Release
            await page.mouse.up()

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.DRAG,
                data={
                    'source': source_selector,
                    'target': target_selector,
                    'distance': ((target_x - source_x) ** 2 + (target_y - source_y) ** 2) ** 0.5
                }
            )

        except Exception as e:
            logger.error(f"Drag interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.DRAG,
                error=str(e)
            )
