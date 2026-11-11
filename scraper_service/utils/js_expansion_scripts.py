"""
Shared JavaScript content expansion scripts for browser-based page capture.

Single source of truth for JS scripts that run in-browser after page load to
expand hidden content (Show More buttons, accordions, collapsed details, lazy
images). Used by both:
- tools/capture_fixture.py (fixture capture pipeline)
- adaptive/crawling_strategy_engine.py (production crawling)

The scripts are parameterized so different consumers can tune timing without
duplicating the entire JS body.
"""


def get_content_expansion_js(
    scroll_increments: int = 5,
    button_click_delay_ms: int = 800,
    accordion_click_delay_ms: int = 500,
    scroll_step_delay_ms: int = 300,
    final_wait_ms: int = 2000,
) -> str:
    """Return JavaScript that expands hidden content on a page.

    Actions performed:
    1. Open all <details> elements
    2. Click "Show More"/"Read More" buttons by text content
    3. Try selector-based Show More buttons
    4. Expand accordion/collapse elements
    5. Remove CSS truncation styles (overflow:hidden, text-overflow:ellipsis, etc.)
    6. Scroll to trigger lazy loading
    7. Force lazy images (data-src -> src)
    8. Final wait for async content

    Args:
    scroll_increments: Max number of viewport-height scrolls (more = more content loaded).
    button_click_delay_ms: Delay after clicking a Show More button.
    accordion_click_delay_ms: Delay after clicking an accordion toggle.
    scroll_step_delay_ms: Delay between scroll increments.
    final_wait_ms: Final wait for async content to settle.
    """
    return f"""
    async function expandAllContent() {{
    console.log('[content-expansion] Starting content expansion...');

    // Helper: React-compatible click that dispatches a proper MouseEvent
    // so React's synthetic event system picks it up (el.click() alone
    // fires a native event that React often ignores).
    function reactClick(el) {{
    el.dispatchEvent(new MouseEvent('click', {{
    bubbles: true, cancelable: true, composed: true, view: window
    }}));
    }}

    // 1. Open all <details> elements
    const detailsElements = document.querySelectorAll('details:not([open])');
    detailsElements.forEach(d => d.setAttribute('open', ''));
    console.log('[content-expansion] Opened ' + detailsElements.length + ' <details> elements');

    // Wait two animation frames so the browser renders the newly-opened
    // <details> content — buttons inside them need to be visible (have a
    // non-null offsetParent) before Phase 2 can click them.
    await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));

    // 2. Click "Show More" buttons by text content
    // BoatTrader/YachtWorld use hashed CSS class names from React builds,
    // so text matching is the only reliable method.
    const showMoreTexts = [
    'show more', 'read more', 'view more', 'show full description',
    'see more', 'expand', 'show all', 'view full',
    'full description', 'continue reading', 'load more',
    'view details', 'show details', 'more details',
    ];
    const allButtons = document.querySelectorAll(
    'button, a[role="button"], [class*="btn"], a, span[role="button"], ' +
    'div[role="button"], [onclick], [class*="toggle"]'
    );
    let clickCount = 0;
    const clickedShowMoreButtons = [];
    for (const btn of allButtons) {{
    const text = (btn.innerText || btn.textContent || '').trim().toLowerCase();
    if (showMoreTexts.some(t => text.includes(t)) && btn.offsetParent !== null) {{
    try {{
    reactClick(btn);
    clickCount++;
    clickedShowMoreButtons.push(btn);
    await new Promise(resolve => setTimeout(resolve, {button_click_delay_ms}));
    }} catch (e) {{
    console.log('[content-expansion] Button click failed:', e);
    }}
    }}
    }}
    console.log('[content-expansion] Clicked ' + clickCount + ' Show More buttons (by text)');

    // 2.5 Post-click verification: if a Show More button was clicked but
    // the parent container still has truncation CSS, force-remove it.
    for (const btn of clickedShowMoreButtons) {{
    const parent = btn.closest('div, section, article');
    if (parent) {{
    const style = window.getComputedStyle(parent);
    if (style.overflow === 'hidden' || (style.maxHeight && parseInt(style.maxHeight) < 500)) {{
    parent.style.maxHeight = 'none';
    parent.style.overflow = 'visible';
    parent.style.webkitLineClamp = 'unset';
    parent.style.display = 'block';
    console.log('[content-expansion] Force-removed truncation from Show More parent');
    }}
    }}
    }}

    // 3. Selector-based Show More buttons
    const selectorShowMore = [
    'button[class*="show-more"]',
    '[data-e2e="show-more-less"]',
    '[data-testid*="show-more"]',
    '[class*="showMore"]',
    '[class*="read-more"]',
    '[class*="readMore"]',
    '[class*="expand-content"]',
    '[class*="view-more"]',
    '[class*="viewMore"]',
    '[class*="full-description"]',
    '[class*="fullDescription"]',
    '[data-action="expand"]',
    '[aria-label*="show more"]',
    '[aria-label*="read more"]',
    ];
    for (const sel of selectorShowMore) {{
    try {{
    const els = document.querySelectorAll(sel);
    for (const el of els) {{
    if (el.offsetParent !== null) {{
    reactClick(el);
    await new Promise(resolve => setTimeout(resolve, {button_click_delay_ms}));
    }}
    }}
    }} catch (e) {{}}
    }}

    // 4. Expand accordion/collapse elements
    const accordionSelectors = [
    '[data-toggle="collapse"]',
    '[aria-expanded="false"]',
    '.accordion-button.collapsed',
    'button.collapsed',
    ];
    for (const sel of accordionSelectors) {{
    try {{
    const els = document.querySelectorAll(sel);
    for (const el of els) {{
    if (el.offsetParent !== null && !el.disabled) {{
    reactClick(el);
    await new Promise(resolve => setTimeout(resolve, {accordion_click_delay_ms}));
    }}
    }}
    }} catch (e) {{}}
    }}

    // 5. Remove CSS truncation styles from content-bearing elements
    const truncationProps = ['overflow', 'text-overflow', '-webkit-line-clamp', 'max-height', 'display'];
    const truncationTargets = document.querySelectorAll(
    'p, div, span, section, article, [class*="description"], [class*="content"], [class*="body"], [class*="text"]'
    );
    let truncationRemoved = 0;
    for (const el of truncationTargets) {{
    const style = window.getComputedStyle(el);
    const text = (el.innerText || '').trim();
    if (text.length < 50) continue;
    // Skip nav/cookie/modal elements
    const cls = (el.className || '').toLowerCase();
    const id = (el.id || '').toLowerCase();
    if (/cookie|consent|nav|modal|popup|banner|overlay|menu|sidebar/.test(cls + ' ' + id)) continue;

    let changed = false;
    if (style.overflow === 'hidden') {{ el.style.overflow = 'visible'; changed = true; }}
    if (style.textOverflow === 'ellipsis') {{ el.style.textOverflow = 'unset'; changed = true; }}
    if (style.webkitLineClamp && style.webkitLineClamp !== 'none') {{
    el.style.webkitLineClamp = 'unset';
    el.style.display = 'block';
    changed = true;
    }}
    if (style.maxHeight && style.maxHeight !== 'none') {{
    const maxH = parseInt(style.maxHeight);
    if (maxH > 0 && maxH < 500) {{ el.style.maxHeight = 'none'; changed = true; }}
    }}
    if (changed) truncationRemoved++;
    }}
    console.log('[content-expansion] Removed CSS truncation from ' + truncationRemoved + ' elements');

    // 6. Scroll page to trigger lazy loading
    const viewportHeight = window.innerHeight;
    const totalHeight = document.body.scrollHeight;
    const maxScrolls = {scroll_increments};
    let scrollsDone = 0;
    for (let pos = 0; pos < totalHeight && scrollsDone < maxScrolls; pos += viewportHeight) {{
    window.scrollTo(0, pos);
    await new Promise(resolve => setTimeout(resolve, {scroll_step_delay_ms}));
    scrollsDone++;
    }}
    window.scrollTo(0, 0); // Scroll back to top

    // 7. Force lazy images
    const lazyImages = document.querySelectorAll('img[data-src]');
    lazyImages.forEach(img => {{
    if (img.dataset.src) {{
    img.src = img.dataset.src;
    }}
    }});
    console.log('[content-expansion] Forced ' + lazyImages.length + ' lazy images');

    // 8. Final wait for async content
    await new Promise(resolve => setTimeout(resolve, {final_wait_ms}));
    console.log('[content-expansion] Content expansion complete');
    }}

    await expandAllContent();
    """


def get_aggressive_expansion_js(
    max_scrolls: int = 10,
    scroll_delay_ms: int = 1500,
    button_click_delay_ms: int = 2000,
    final_wait_ms: int = 5000,
) -> str:
    """Return aggressive JavaScript for maximum content extraction.

    Goes beyond standard expansion with:
    - incremental scrolling with new-content detection
    - More expand selectors including class-based matching
    - Form filter submission to trigger default results
    - Hover state and tooltip triggering
    - Forced lazy element loading

    Args:
    max_scrolls: Maximum scroll iterations.
    scroll_delay_ms: Delay between scroll iterations.
    button_click_delay_ms: Delay after clicking expand buttons.
    final_wait_ms: Final wait.
    """
    return f"""
    async function aggressiveExtraction() {{
    console.log('Starting aggressive extraction...');

    // 1. scrolling
    let totalScrolls = 0;
    const maxScrolls = {max_scrolls};

    while (totalScrolls < maxScrolls) {{
    const beforeHeight = document.body.scrollHeight;

    // Scroll down
    window.scrollTo(0, document.body.scrollHeight);
    await new Promise(resolve => setTimeout(resolve, {scroll_delay_ms}));

    // Check for new content
    const afterHeight = document.body.scrollHeight;
    if (beforeHeight === afterHeight) {{
    // Try alternative scroll strategies
    window.scrollBy(0, window.innerHeight);
    await new Promise(resolve => setTimeout(resolve, 1000));

    const finalHeight = document.body.scrollHeight;
    if (finalHeight === beforeHeight) break;
    }}

    totalScrolls++;
    }}

    // 2. Click all expandable elements
    const expandableSelectors = [
    'button:contains("Show")',
    'button:contains("Load")',
    'button:contains("More")',
    'button:contains("Expand")',
    '[class*="expand"]',
    '[class*="show-more"]',
    '[class*="load-more"]',
    '[data-toggle="collapse"]',
    '.accordion button',
    '.dropdown button'
    ];

    for (const selector of expandableSelectors) {{
    try {{
    const elements = document.querySelectorAll(selector);
    for (const element of elements) {{
    if (element.offsetParent !== null && !element.disabled) {{
    element.click();
    await new Promise(resolve => setTimeout(resolve, {button_click_delay_ms}));
    }}
    }}
    }} catch (e) {{
    console.log('Expansion failed for selector:', selector, e);
    }}
    }}

    // 3. Handle forms and filters (carefully)
    const filterForms = document.querySelectorAll('form[class*="filter"], form[class*="search"]');
    for (const form of filterForms) {{
    try {{
    // Submit empty filters to get default results
    const submitBtn = form.querySelector('button[type="submit"], input[type="submit"]');
    if (submitBtn && submitBtn.offsetParent !== null) {{
    submitBtn.click();
    await new Promise(resolve => setTimeout(resolve, 3000));
    }}
    }} catch (e) {{
    console.log('Form submission failed:', e);
    }}
    }}

    // 4. Trigger hover states and tooltips
    const interactiveElements = document.querySelectorAll('[title], [data-tooltip],.tooltip-trigger');
    for (const element of interactiveElements) {{
    try {{
    element.dispatchEvent(new MouseEvent('mouseover', {{ bubbles: true }}));
    await new Promise(resolve => setTimeout(resolve, 500));
    }} catch (e) {{
    console.log('Hover trigger failed:', e);
    }}
    }}

    // 5. Force load of lazy content
    const lazyElements = document.querySelectorAll('[data-src], [data-lazy],.lazy');
    lazyElements.forEach(element => {{
    try {{
    element.scrollIntoView();
    if (element.dataset.src) {{
    element.src = element.dataset.src;
    }}
    }} catch (e) {{
    console.log('Lazy load failed:', e);
    }}
    }});

    // 6. Final wait
    await new Promise(resolve => setTimeout(resolve, {final_wait_ms}));

    console.log('Aggressive extraction completed');
    }}

    await aggressiveExtraction();
    """
