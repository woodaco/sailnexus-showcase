"""Interaction mixin for :class:`DynamicContentHandler`.

Methods that drive the page (scrolling, clicking load-more, paginating,
waiting for AJAX, triggering lazy-load) once a pattern has been detected.
"""

import time
from datetime import datetime, timezone
from typing import Any, Dict

from ._logger import logger


class InteractionMixin:
    async def handle_dynamic_content(
        self,
        crawl_result: Any,
        url: str,
        interaction_requirements: Dict[str, Any],
        crawler_session: Any = None
    ) -> Dict[str, Any]:
        """Handle dynamic content based on detected patterns"""
        try:
            logger.info(f"Handling dynamic content for {url}")

            handling_result = {
                'url': url,
                'interactions_performed': [],
                'content_changes': [],
                'success': False,
                'final_content': None,
                'performance_metrics': {}
            }

            if not crawler_session:
                logger.error("No crawler session provided for dynamic content handling")
                handling_result['error'] = "No crawler session available"
                return handling_result

            start_time = time.time()

            # Execute interaction strategies based on requirements
            for interaction_type, requirements in interaction_requirements.items():
                try:
                    interaction_result = await self._execute_interaction_strategy(
                        interaction_type, requirements, crawler_session, url
                    )

                    handling_result['interactions_performed'].append({
                        'type': interaction_type,
                        'result': interaction_result,
                        'timestamp': datetime.now(timezone.utc).isoformat()
                    })

                    if interaction_result.get('success', False):
                        self.interaction_metrics['successful_interactions'] += 1
                        self.interaction_metrics['content_loaded'] += interaction_result.get('content_added', 0)
                    else:
                        self.interaction_metrics['failed_interactions'] += 1

                    self.interaction_metrics['total_interactions'] += 1

                    # Track interaction types
                    if interaction_type not in self.interaction_metrics['interaction_types']:
                        self.interaction_metrics['interaction_types'][interaction_type] = 0
                    self.interaction_metrics['interaction_types'][interaction_type] += 1

                except Exception as e:
                    logger.error(f"Failed to execute {interaction_type} interaction: {e}")
                    handling_result['interactions_performed'].append({
                        'type': interaction_type,
                        'error': str(e),
                        'timestamp': datetime.now(timezone.utc).isoformat()
                    })

            # Get final content after all interactions
            final_result = await self._get_final_content(crawler_session)
            if final_result:
                handling_result['final_content'] = final_result
                handling_result['success'] = True

            # Performance metrics
            handling_result['performance_metrics'] = {
                'total_time_seconds': time.time() - start_time,
                'interactions_count': len(handling_result['interactions_performed']),
                'successful_interactions': sum(1 for i in handling_result['interactions_performed']
                                             if i.get('result', {}).get('success', False))
            }

            logger.info(f"Dynamic content handling completed in {handling_result['performance_metrics']['total_time_seconds']:.2f}s")
            return handling_result

        except Exception as e:
            logger.error(f"Failed to handle dynamic content: {e}")
            return {'error': str(e)}

    async def _execute_interaction_strategy(
        self,
        interaction_type: str,
        requirements: Dict[str, Any],
        crawler_session: Any,
        url: str
    ) -> Dict[str, Any]:
        """Execute specific interaction strategy"""
        try:
            if interaction_type == 'infinite_scroll':
                return await self._handle_infinite_scroll(requirements, crawler_session)
            elif interaction_type == 'load_more_button':
                return await self._handle_load_more_buttons(requirements, crawler_session)
            elif interaction_type == 'pagination':
                return await self._handle_pagination(requirements, crawler_session, url)
            elif interaction_type == 'ajax_content':
                return await self._handle_ajax_content(requirements, crawler_session)
            elif interaction_type == 'lazy_loading':
                return await self._handle_lazy_loading(requirements, crawler_session)
            else:
                return {'success': False, 'error': f'Unknown interaction type: {interaction_type}'}

        except Exception as e:
            logger.error(f"Failed to execute {interaction_type} strategy: {e}")
            return {'success': False, 'error': str(e)}

    async def _handle_infinite_scroll(self, requirements: Dict[str, Any], crawler_session: Any) -> Dict[str, Any]:
        """Handle infinite scroll interactions"""
        try:
            max_scrolls = requirements.get('max_scrolls', 10)
            scroll_delay = requirements.get('scroll_delay', 2000)

            js_code = f"""
            async function handleInfiniteScroll() {{
            let scrollCount = 0;
            let noChangeCount = 0;
            let lastHeight = document.body.scrollHeight;
            const maxScrolls = {max_scrolls};
            const scrollDelay = {scroll_delay};

            console.log('Starting infinite scroll handling...');

            while (scrollCount < maxScrolls && noChangeCount < 3) {{
            // Scroll to bottom
            const currentHeight = document.body.scrollHeight;
            window.scrollTo(0, currentHeight);

            // Wait for content to load
            await new Promise(resolve => setTimeout(resolve, scrollDelay));

            const newHeight = document.body.scrollHeight;
            if (newHeight === lastHeight) {{
            noChangeCount++;
            console.log('No height change detected, attempt:', noChangeCount);
            }} else {{
            noChangeCount = 0;
            lastHeight = newHeight;
            console.log('New content loaded, height changed to:', newHeight);
            }}

            scrollCount++;
            }}

            console.log('Infinite scroll completed. Total scrolls:', scrollCount);
            return {{
            scrollsPerformed: scrollCount,
            finalHeight: document.body.scrollHeight,
            success: true
            }};
            }}

            const result = await handleInfiniteScroll();
            result;
            """

            # Execute the scroll script
            if hasattr(crawler_session, 'evaluate'):
                result = await crawler_session.evaluate(js_code)
                return {
                    'success': True,
                    'scrolls_performed': result.get('scrollsPerformed', 0),
                    'final_height': result.get('finalHeight', 0),
                    'content_added': 1  # Estimate
                }
            else:
                logger.warning("Crawler session does not support JavaScript evaluation")
                return {'success': False, 'error': 'JavaScript evaluation not supported'}

        except Exception as e:
            logger.error(f"Infinite scroll handling failed: {e}")
            return {'success': False, 'error': str(e)}

    async def _handle_load_more_buttons(self, requirements: Dict[str, Any], crawler_session: Any) -> Dict[str, Any]:
        """Handle load more button interactions"""
        try:
            max_clicks = requirements.get('max_clicks', 20)
            click_delay = requirements.get('click_delay', 3000)

            js_code = f"""
            async function handleLoadMoreButtons() {{
            const maxClicks = {max_clicks};
            const clickDelay = {click_delay};
            let clickCount = 0;

            const selectors = [
            'button:contains("Load More")',
            'button:contains("Show More")',
            'button:contains("View More")',
            '[class*="load-more"]',
            '[class*="show-more"]',
            '[data-action*="load"]'
            ];

            console.log('Starting load more button handling...');

            while (clickCount < maxClicks) {{
            let buttonFound = false;

            for (const selector of selectors) {{
            try {{
            const buttons = document.querySelectorAll(selector);
            for (const button of buttons) {{
            if (button.offsetParent !== null && !button.disabled) {{
            console.log('Clicking button:', button.innerText);
            button.click();
            buttonFound = true;
            clickCount++;

            // Wait for content to load
            await new Promise(resolve => setTimeout(resolve, clickDelay));
            break;
            }}
            }}

            if (buttonFound) break;
            }} catch (e) {{
            console.log('Error with selector', selector, ':', e);
            }}
            }}

            if (!buttonFound) {{
            console.log('No more buttons found');
            break;
            }}
            }}

            console.log('Load more completed. Buttons clicked:', clickCount);
            return {{
            buttonsClicked: clickCount,
            success: true
            }};
            }}

            const result = await handleLoadMoreButtons();
            result;
            """

            # Execute the button clicking script
            if hasattr(crawler_session, 'evaluate'):
                result = await crawler_session.evaluate(js_code)
                return {
                    'success': True,
                    'buttons_clicked': result.get('buttonsClicked', 0),
                    'content_added': result.get('buttonsClicked', 0)  # Estimate 1 content unit per button
                }
            else:
                return {'success': False, 'error': 'JavaScript evaluation not supported'}

        except Exception as e:
            logger.error(f"Load more button handling failed: {e}")
            return {'success': False, 'error': str(e)}

    async def _handle_pagination(self, requirements: Dict[str, Any], crawler_session: Any, base_url: str) -> Dict[str, Any]:
        """Handle pagination navigation"""
        try:
            max_pages = requirements.get('max_pages', 50)
            current_page = 1
            pages_visited = []

            js_code = """
            function findNextPageLink() {
            const nextSelectors = [
            'a:contains("Next")',
            'a:contains(">")',
            'a:contains("»")',
            '.pagination a[rel="next"]',
            '.pager a.next',
            'a[href*="page=' + (parseInt(new URLSearchParams(window.location.search).get('page') || '1') + 1) + '"]'
            ];

            for (const selector of nextSelectors) {
            try {
            const elements = document.querySelectorAll(selector);
            for (const element of elements) {
            if (element.offsetParent !== null && element.href) {
            return element.href;
            }
            }
            } catch (e) {
            console.log('Error with next selector:', e);
            }
            }

            return null;
            }

            findNextPageLink();
            """

            # For pagination, we would typically need to navigate to new URLs
            # This is a simplified implementation that focuses on detecting next page links
            if hasattr(crawler_session, 'evaluate'):
                next_page_url = await crawler_session.evaluate(js_code)

                if next_page_url and current_page < max_pages:
                    # In a real implementation, you would navigate to next_page_url
                    # and repeat the process
                    pages_visited.append(next_page_url)

                return {
                    'success': True,
                    'pages_found': len(pages_visited),
                    'next_page_url': next_page_url,
                    'content_added': len(pages_visited)
                }
            else:
                return {'success': False, 'error': 'JavaScript evaluation not supported'}

        except Exception as e:
            logger.error(f"Pagination handling failed: {e}")
            return {'success': False, 'error': str(e)}

    async def _handle_ajax_content(self, requirements: Dict[str, Any], crawler_session: Any) -> Dict[str, Any]:
        """Handle AJAX content loading"""
        try:
            ajax_timeout = requirements.get('ajax_timeout', 10000)

            js_code = f"""
            async function waitForAjaxContent() {{
            const timeout = {ajax_timeout};
            const startTime = Date.now();

            // Monitor for AJAX requests
            let ajaxRequestCount = 0;
            let ajaxCompleteCount = 0;

            // Override XMLHttpRequest
            const originalXHROpen = XMLHttpRequest.prototype.open;
            const originalXHRSend = XMLHttpRequest.prototype.send;

            XMLHttpRequest.prototype.open = function() {{
            ajaxRequestCount++;
            this.addEventListener('loadend', function() {{
            ajaxCompleteCount++;
            }});
            return originalXHROpen.apply(this, arguments);
            }};

            // Wait for pending AJAX requests to complete
            while (Date.now() - startTime < timeout) {{
            if (ajaxRequestCount > 0 && ajaxRequestCount === ajaxCompleteCount) {{
            console.log('All AJAX requests completed');
            break;
            }}

            await new Promise(resolve => setTimeout(resolve, 500));
            }}

            // Restore original methods
            XMLHttpRequest.prototype.open = originalXHROpen;
            XMLHttpRequest.prototype.send = originalXHRSend;

            return {{
            ajaxRequestCount: ajaxRequestCount,
            ajaxCompleteCount: ajaxCompleteCount,
            success: true
            }};
            }}

            const result = await waitForAjaxContent();
            result;
            """

            if hasattr(crawler_session, 'evaluate'):
                result = await crawler_session.evaluate(js_code)
                return {
                    'success': True,
                    'ajax_requests': result.get('ajaxRequestCount', 0),
                    'ajax_completed': result.get('ajaxCompleteCount', 0),
                    'content_added': 1 if result.get('ajaxCompleteCount', 0) > 0 else 0
                }
            else:
                return {'success': False, 'error': 'JavaScript evaluation not supported'}

        except Exception as e:
            logger.error(f"AJAX content handling failed: {e}")
            return {'success': False, 'error': str(e)}

    async def _handle_lazy_loading(self, requirements: Dict[str, Any], crawler_session: Any) -> Dict[str, Any]:
        """Handle lazy loading content"""
        try:
            js_code = """
            async function triggerLazyLoading() {
            const lazySelectors = [
            'img[data-src]',
            '[data-lazy]',
            '.lazy',
            '[loading="lazy"]',
            'img[data-srcset]'
            ];

            let elementsProcessed = 0;

            for (const selector of lazySelectors) {
            const elements = document.querySelectorAll(selector);

            for (const element of elements) {
            try {
            // Scroll element into view
            element.scrollIntoView({ behavior: 'smooth', block: 'center' });

            // Trigger data-src loading
            if (element.dataset.src) {
            element.src = element.dataset.src;
            }

            // Trigger data-srcset loading
            if (element.dataset.srcset) {
            element.srcset = element.dataset.srcset;
            }

            // Dispatch intersection event for modern lazy loading
            const event = new Event('intersectionObserver');
            element.dispatchEvent(event);

            elementsProcessed++;

            // Small delay between elements
            await new Promise(resolve => setTimeout(resolve, 100));
            } catch (e) {
            console.log('Error processing lazy element:', e);
            }
            }
            }

            // Final wait for all lazy content to load
            await new Promise(resolve => setTimeout(resolve, 2000));

            console.log('Lazy loading completed. Elements processed:', elementsProcessed);
            return {
            elementsProcessed: elementsProcessed,
            success: true
            };
            }

            const result = await triggerLazyLoading();
            result;
            """

            if hasattr(crawler_session, 'evaluate'):
                result = await crawler_session.evaluate(js_code)
                return {
                    'success': True,
                    'elements_processed': result.get('elementsProcessed', 0),
                    'content_added': 1 if result.get('elementsProcessed', 0) > 0 else 0
                }
            else:
                return {'success': False, 'error': 'JavaScript evaluation not supported'}

        except Exception as e:
            logger.error(f"Lazy loading handling failed: {e}")
            return {'success': False, 'error': str(e)}

    async def _get_final_content(self, crawler_session: Any) -> Any:
        """Get final page content after all interactions"""
        try:
            # This would typically get the updated page content
            # Implementation depends on crawler session interface
            if hasattr(crawler_session, 'get_content'):
                return await crawler_session.get_content()
            elif hasattr(crawler_session, 'page'):
                # For playwright-style sessions
                content = await crawler_session.page.content()
                return content
            else:
                logger.warning("Unable to get final content from crawler session")
                return None

        except Exception as e:
            logger.error(f"Failed to get final content: {e}")
            return None
