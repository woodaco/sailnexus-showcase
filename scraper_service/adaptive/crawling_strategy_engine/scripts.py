"""JavaScript script generators and user agent rotation for crawling strategies.

Houses the interaction/adaptive/aggressive/infinite-scroll/load-more JS
expansion scripts plus the random user-agent helper. Behavior unchanged.
"""


class ScriptsMixin:
    """Mixin providing JS script generators consumed by strategy configs."""

    def _get_interaction_script(self) -> str:
        """Get JavaScript for interactive crawling"""
        return """
        async function performInteractions() {
        // Scroll to load more content
        let scrollCount = 0;
        const maxScrolls = 5;

        while (scrollCount < maxScrolls) {
        const beforeHeight = document.body.scrollHeight;
        window.scrollTo(0, document.body.scrollHeight);
        await new Promise(resolve => setTimeout(resolve, 2000));

        const afterHeight = document.body.scrollHeight;
        if (beforeHeight === afterHeight) break;
        scrollCount++;
        }

        // Click load more buttons
        const loadMoreSelectors = [
        'button:contains("Load More")',
        'button:contains("Show More")',
        'button:contains("View More")',
        '[class*="load-more"]',
        '[class*="show-more"]',
        '.btn:contains("More")'
        ];

        for (const selector of loadMoreSelectors) {
        try {
        const buttons = document.querySelectorAll(selector);
        for (const button of buttons) {
        if (button.offsetParent !== null) {
        button.click();
        await new Promise(resolve => setTimeout(resolve, 3000));
        }
        }
        } catch (e) {
        console.log('Load more interaction failed:', e);
        }
        }

        // Handle pagination
        const nextButtons = document.querySelectorAll('a[href*="page"], a:contains("Next"), a:contains(">")');
        if (nextButtons.length > 0) {
        console.log('Pagination detected:', nextButtons.length, 'buttons');
        }

        // Final wait for any async content
        await new Promise(resolve => setTimeout(resolve, 2000));
        }

        await performInteractions();
        """

    def _get_adaptive_script(self) -> str:
        """Get JavaScript for adaptive content extraction"""
        return """
        async function adaptiveExtraction() {
        // Detect content type and adjust behavior
        const contentIndicators = {
        listings: ['boat', 'yacht', 'price', 'year', 'length', 'for sale'],
        navigation: ['category', 'browse', 'search', 'filter'],
        details: ['specifications', 'description', 'contact', 'gallery']
        };

        const pageText = document.body.innerText.toLowerCase();
        let contentType = 'unknown';
        let maxMatches = 0;

        for (const [type, indicators] of Object.entries(contentIndicators)) {
        const matches = indicators.filter(indicator => pageText.includes(indicator)).length;
        if (matches > maxMatches) {
        maxMatches = matches;
        contentType = type;
        }
        }

        console.log('Detected content type:', contentType);

        // Adaptive behavior based on content type
        if (contentType === 'listings') {
        // For listing pages, scroll to load all items
        let scrollCount = 0;
        const maxScrolls = 3;

        while (scrollCount < maxScrolls) {
        const beforeHeight = document.body.scrollHeight;
        window.scrollTo(0, document.body.scrollHeight);
        await new Promise(resolve => setTimeout(resolve, 2000));

        const afterHeight = document.body.scrollHeight;
        if (beforeHeight === afterHeight) break;
        scrollCount++;
        }
        } else if (contentType === 'details') {
        // For detail pages, ensure all tabs/sections are loaded
        const tabs = document.querySelectorAll('a[href*="#"], button[data-tab],.tab');
        for (const tab of tabs) {
        try {
        tab.click();
        await new Promise(resolve => setTimeout(resolve, 1000));
        } catch (e) {
        console.log('Tab interaction failed:', e);
        }
        }
        }

        // Universal enhancements
        // Trigger lazy loading
        const images = document.querySelectorAll('img[data-src], img[loading="lazy"]');
        images.forEach(img => {
        if (img.dataset.src) {
        img.src = img.dataset.src;
        }
        img.scrollIntoView();
        });

        await new Promise(resolve => setTimeout(resolve, 2000));
        }

        await adaptiveExtraction();
        """

    def _get_aggressive_script(self) -> str:
        """Get JavaScript for aggressive content extraction.

        Delegates to the shared js_expansion_scripts module to avoid
        duplicating the same JS across capture_fixture.py and the engine.
        """
        from utils.js_expansion_scripts import get_aggressive_expansion_js
        return get_aggressive_expansion_js(
            max_scrolls=10,
            scroll_delay_ms=1500,
            button_click_delay_ms=2000,
            final_wait_ms=5000,
        )

    def _get_infinite_scroll_script(self) -> str:
        """Get JavaScript for infinite scroll handling"""
        return """
        async function handleInfiniteScroll() {
        let scrollCount = 0;
        const maxScrolls = 8;
        let noChangeCount = 0;
        let lastHeight = document.body.scrollHeight;

        while (scrollCount < maxScrolls && noChangeCount < 3) {
        // Scroll to bottom
        window.scrollTo(0, document.body.scrollHeight);

        // Wait for content to load
        await new Promise(resolve => setTimeout(resolve, 3000));

        const currentHeight = document.body.scrollHeight;
        if (currentHeight === lastHeight) {
        noChangeCount++;
        } else {
        noChangeCount = 0;
        lastHeight = currentHeight;
        }

        scrollCount++;
        }

        console.log('Infinite scroll completed. Final scrolls:', scrollCount);
        }

        await handleInfiniteScroll();
        """

    def _get_load_more_script(self) -> str:
        """Get JavaScript for load more button handling"""
        return """
        async function handleLoadMoreButtons() {
        const loadMoreSelectors = [
        'button:contains("Load More")',
        'button:contains("Show More")',
        '[class*="load-more"]',
        '[class*="show-more"]',
        '[data-action="load-more"]'
        ];

        let clickCount = 0;
        const maxClicks = 10;

        while (clickCount < maxClicks) {
        let buttonFound = false;

        for (const selector of loadMoreSelectors) {
        const buttons = document.querySelectorAll(selector);

        for (const button of buttons) {
        if (button.offsetParent !== null && !button.disabled && button.innerText.trim() !== '') {
        console.log('Clicking load more button:', button.innerText);
        button.click();
        buttonFound = true;
        clickCount++;

        // Wait for content to load
        await new Promise(resolve => setTimeout(resolve, 4000));
        break;
        }
        }

        if (buttonFound) break;
        }

        if (!buttonFound) {
        console.log('No more load buttons found');
        break;
        }
        }

        console.log('Load more completed. Buttons clicked:', clickCount);
        }

        await handleLoadMoreButtons();
        """

    def _get_random_user_agent(self) -> str:
        """Get random user agent for rotation"""
        user_agents = [
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36",
            "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:89.0) Gecko/20100101 Firefox/89.0",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10.15; rv:89.0) Gecko/20100101 Firefox/89.0"
        ]
        import random
        return random.choice(user_agents)
