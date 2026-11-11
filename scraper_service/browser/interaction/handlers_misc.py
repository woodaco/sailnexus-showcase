"""Misc handlers: execute_js, screenshot, extract; element-finding + selector helpers."""

import re
import time
from typing import Any, Dict, Optional

import structlog

logger = structlog.get_logger(__name__)
from models.protocols import BrowserPage

from .models import InteractionResult, InteractionType


class MiscHandlersMixin:
    async def _handle_execute_js(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Execute JavaScript code"""
        try:
            script = interaction.get('script')
            if not script:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.EXECUTE_JS,
                    error="No script provided"
                )

            result = await page.evaluate(script)

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.EXECUTE_JS,
                data={'result': result}
            )

        except Exception as e:
            logger.error(f"Execute JS failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.EXECUTE_JS,
                error=str(e)
            )

    async def _handle_screenshot(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Take screenshot"""
        try:
            path = interaction.get('path', f'screenshot_{int(time.time())}.png')
            full_page = interaction.get('full_page', False)
            selector = interaction.get('selector')

            if selector:
                element = await self._find_element_robust(page, selector)
                if element:
                    screenshot = await element.screenshot(path=path)
                else:
                    return InteractionResult(
                        success=False,
                        interaction_type=InteractionType.SCREENSHOT,
                        error=f"Element not found: {selector}"
                    )
            else:
                screenshot = await page.screenshot(path=path, full_page=full_page)

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.SCREENSHOT,
                data={'path': path, 'size': len(screenshot) if screenshot else 0}
            )

        except Exception as e:
            logger.error(f"Screenshot failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.SCREENSHOT,
                error=str(e)
            )

    async def _handle_extract(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Extract data from page"""
        try:
            extractors = interaction.get('extractors', [])
            data = {}

            for extractor in extractors:
                name = extractor.get('name')
                selector = extractor.get('selector')
                attribute = extractor.get('attribute', 'textContent')
                multiple = extractor.get('multiple', False)

                if multiple:
                    result = await page.evaluate(f"""
                    Array.from(document.querySelectorAll('{selector}')).map(el =>
                    el.{attribute} || el.getAttribute('{attribute}')
                    )
                    """)
                else:
                    result = await page.evaluate(f"""
                    const el = document.querySelector('{selector}');
                    el ? (el.{attribute} || el.getAttribute('{attribute}')) : null
                    """)

                data[name] = result

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.EXTRACT,
                data=data
            )

        except Exception as e:
            logger.error(f"Extract failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.EXTRACT,
                error=str(e)
            )

    async def _find_element_robust(self, page: BrowserPage, selector: str) -> Optional[Any]:
        """Find element using multiple strategies"""
        try:
            # Try direct selector first
            try:
                element = await page.wait_for_selector(selector, timeout=5000)
                if element:
                    return element
            except Exception:  # Intentional: selector may not match; fall through to alternatives
                pass

            # Try alternative selector strategies
            for strategy in self.selector_strategies:
                if re.match(strategy['pattern'], selector):
                    continue  # Skip same type

                # Generate alternative selector
                # This would need actual element analysis in real implementation
                alt_selector = self._generate_alternative_selector(selector, strategy)
                if alt_selector:
                    try:
                        element = await page.wait_for_selector(alt_selector, timeout=2000)
                        if element:
                            logger.debug(f"Found element with alternative selector: {alt_selector}")
                            return element
                    except Exception:  # Intentional: alternative selector may not match; try next strategy
                        continue

            return None

        except Exception as e:
            logger.debug(f"Element finding failed: {e}")
            return None

    def _generate_alternative_selector(self, original: str, strategy: Dict[str, Any]) -> Optional[str]:
        """Generate alternative selector based on strategy"""
        # This is a simplified version - real implementation would analyze the DOM
        return None

    def _generate_data_selector(self, element: Dict[str, Any]) -> Optional[str]:
        """Generate data attribute selector"""
        for key, value in element.items():
            if key.startswith('data-'):
                return f"[{key}='{value}']"
        return None

    def _generate_aria_selector(self, element: Dict[str, Any]) -> Optional[str]:
        """Generate ARIA attribute selector"""
        for key, value in element.items():
            if key.startswith('aria-'):
                return f"[{key}='{value}']"
        return None

    def _generate_xpath(self, element: Dict[str, Any]) -> str:
        """Generate XPath selector"""
        # Simplified XPath generation
        tag = element.get('tag', 'div')
        if element.get('id'):
            return f"//{tag}[@id='{element['id']}']"
        elif element.get('class'):
            return f"//{tag}[@class='{element['class'][0]}']"
        return f"//{tag}"

    def _generate_complex_css(self, element: Dict[str, Any]) -> str:
        """Generate complex CSS selector"""
        selectors = []

        if element.get('tag'):
            selectors.append(element['tag'])
        if element.get('id'):
            selectors.append(f"#{element['id']}")
        if element.get('class'):
            for cls in element['class']:
                selectors.append(f".{cls}")

        return ''.join(selectors) if selectors else 'div'
