"""Form-input handlers: type (with typo simulation), select, wait."""

import asyncio
import random
from typing import Any, Dict

import structlog

logger = structlog.get_logger(__name__)
from models.protocols import BrowserPage

from .models import InteractionResult, InteractionType


class InputHandlersMixin:
    async def _handle_type(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle typing with human-like behavior"""
        try:
            selector = interaction.get('selector')
            text = interaction.get('text', '')
            clear_first = interaction.get('clear', True)

            element = await self._find_element_robust(page, selector)
            if not element:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.TYPE,
                    error=f"Element not found: {selector}"
                )

            # Focus element
            await element.click()
            await asyncio.sleep(0.1)

            # Clear existing text if needed
            if clear_first:
                await element.select_all()
                await page.keyboard.press('Delete')
                await asyncio.sleep(0.1)

            # Type with human-like behavior
            typed_text = await self._type_human_like(page, text)

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.TYPE,
                data={
                    'selector': selector,
                    'text': text,
                    'typed': typed_text
                }
            )

        except Exception as e:
            logger.error(f"Type interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.TYPE,
                error=str(e)
            )

    async def _type_human_like(self, page: BrowserPage, text: str) -> str:
        """Type text with human-like patterns"""
        typed = []
        typing_config = self.human_behavior_config['typing']

        # Simulate burst typing for common words
        words = text.split()

        for word_idx, word in enumerate(words):
            if word_idx > 0:
                # Add space
                await page.keyboard.type(' ')
                typed.append(' ')

            # Decide typing pattern
            if random.random() < typing_config['burst_typing_probability'] and len(word) < 6:
                # Burst type short words
                await page.keyboard.type(word)
                typed.append(word)
            else:
                # Type character by character
                for char_idx, char in enumerate(word):
                    # Simulate typo
                    if random.random() < typing_config['typo_probability']:
                        wrong_char = random.choice('abcdefghijklmnopqrstuvwxyz')
                        await page.keyboard.type(wrong_char)
                        typed.append(wrong_char)

                        # Correct typo
                        if random.random() < typing_config['correction_probability']:
                            await asyncio.sleep(random.uniform(0.1, 0.3))
                            await page.keyboard.press('Backspace')
                            typed.pop()

                    # Type correct character
                    await page.keyboard.type(char)
                    typed.append(char)

                    # Variable delay between characters
                    base_delay = typing_config['base_delay_ms']
                    variance = typing_config['variance_ms']
                    delay = random.gauss(base_delay, variance)
                    delay = max(20, min(300, delay))  # Clamp to reasonable range
                    await asyncio.sleep(delay / 1000)

        return ''.join(typed)

    async def _handle_select(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle select/dropdown interaction"""
        try:
            selector = interaction.get('selector')
            value = interaction.get('value')
            by = interaction.get('by', 'value')  # value, label, index

            element = await self._find_element_robust(page, selector)
            if not element:
                return InteractionResult(
                    success=False,
                    interaction_type=InteractionType.SELECT,
                    error=f"Element not found: {selector}"
                )

            # Click to open dropdown
            await element.click()
            await asyncio.sleep(0.2)

            # Select option
            if by == 'value':
                await element.select_option(value=value)
            elif by == 'label':
                await element.select_option(label=value)
            elif by == 'index':
                await element.select_option(index=value)

            # Get selected value
            selected = await element.evaluate('el => el.value')

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.SELECT,
                data={
                    'selector': selector,
                    'selected': selected,
                    'by': by
                }
            )

        except Exception as e:
            logger.error(f"Select interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.SELECT,
                error=str(e)
            )

    async def _handle_wait(self, page: BrowserPage, interaction: Dict[str, Any]) -> InteractionResult:
        """Handle wait interaction"""
        try:
            wait_type = interaction.get('wait_type', 'time')

            if wait_type == 'time':
                duration = interaction.get('duration', 1000)
                await asyncio.sleep(duration / 1000)

            elif wait_type == 'selector':
                selector = interaction.get('selector')
                timeout = interaction.get('timeout', 30000)
                await page.wait_for_selector(selector, timeout=timeout)

            elif wait_type == 'navigation':
                timeout = interaction.get('timeout', 30000)
                await page.wait_for_navigation(timeout=timeout)

            elif wait_type == 'network':
                await page.wait_for_load_state('networkidle')

            elif wait_type == 'function':
                function = interaction.get('function')
                timeout = interaction.get('timeout', 30000)
                await page.wait_for_function(function, timeout=timeout)

            return InteractionResult(
                success=True,
                interaction_type=InteractionType.WAIT,
                data={'wait_type': wait_type}
            )

        except Exception as e:
            logger.error(f"Wait interaction failed: {e}")
            return InteractionResult(
                success=False,
                interaction_type=InteractionType.WAIT,
                error=str(e)
            )
