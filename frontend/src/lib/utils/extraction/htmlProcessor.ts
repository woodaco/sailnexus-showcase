/**
 * Shared HTML processing utilities for DOM replay / extraction preview.
 *
 * Extracted from DomReplayViewer.svelte and ExtractionComparisonView.svelte to
 * eliminate duplication.  All functions are pure TypeScript with no Svelte
 * dependencies.
 */

// URL helpers

/**
 * Extract the base URL (protocol + host) from a full URL string.
 * Returns `null` if the URL is invalid.
 *
 * @example
 *   getBaseUrl('https://example.com/boats/123?foo=bar')
 *   // => 'https://example.com'
 */
export function getBaseUrl(url: string): string | null {
	try {
		const parsed = new URL(url);
		return `${parsed.protocol}//${parsed.host}`;
	} catch {
		return null;
	}
}

// Base tag injection

/**
 * Add (or update) a `<base>` tag in the document so that relative URLs
 * resolve against the original source site.
 *
 * The base href is set to `protocol://host/` derived from `sourceUrl`.
 * If the URL is invalid, the function is a no-op.
 */
export function injectBaseTag(doc: Document, sourceUrl: string): void {
	const baseUrl = getBaseUrl(sourceUrl);
	if (!baseUrl) return;

	let baseTag = doc.querySelector('base');
	if (!baseTag) {
		baseTag = doc.createElement('base');
		doc.head?.insertBefore(baseTag, doc.head.firstChild);
	}
	baseTag.href = baseUrl + '/';
}

// Relative-URL rewriting

/**
 * Make a relative URL absolute given a base origin.
 * Ignores URLs that are already absolute or use data:/blob: schemes.
 */
function toAbsolute(relativeUrl: string, baseUrl: string): string | null {
	if (
		!relativeUrl ||
		relativeUrl.startsWith('http') ||
		relativeUrl.startsWith('data:') ||
		relativeUrl.startsWith('blob:') ||
		relativeUrl.startsWith('#')
	) {
		return null;
	}
	return relativeUrl.startsWith('/') ? baseUrl + relativeUrl : baseUrl + '/' + relativeUrl;
}

/**
 * Rewrite all relative URLs inside a parsed Document to absolute URLs.
 *
 * Handles:
 *   - `src` attributes (images, scripts, etc.)
 *   - `srcset` attributes (responsive images)
 *   - `link[href]` (stylesheets, favicons)
 *   - Inline `style` `url()` references
 *   - Lazy-loading data attributes (`data-src`, `data-lazy-src`, etc.)
 */
export function rewriteRelativeUrls(doc: Document, baseUrl: string): void {
	if (!baseUrl) return;

	// src attributes
	doc.querySelectorAll('[src]').forEach((el) => {
		const src = el.getAttribute('src');
		if (src) {
			const abs = toAbsolute(src, baseUrl);
			if (abs) el.setAttribute('src', abs);
		}
	});

	// srcset attributes
	doc.querySelectorAll('[srcset]').forEach((el) => {
		const srcset = el.getAttribute('srcset');
		if (srcset) {
			const rewritten = srcset
				.split(',')
				.map((entry) => {
					const parts = entry.trim().split(/\s+/);
					if (parts[0]) {
						const abs = toAbsolute(parts[0], baseUrl);
						if (abs) parts[0] = abs;
					}
					return parts.join(' ');
				})
				.join(', ');
			el.setAttribute('srcset', rewritten);
		}
	});

	// link[href] (stylesheets, etc.)
	doc.querySelectorAll('link[href]').forEach((el) => {
		const href = el.getAttribute('href');
		if (href) {
			const abs = toAbsolute(href, baseUrl);
			if (abs) el.setAttribute('href', abs);
		}
	});

	// Inline style url() references
	doc.querySelectorAll('[style]').forEach((el) => {
		const style = el.getAttribute('style');
		if (style && style.includes('url(')) {
			const rewritten = style.replace(
				/url\(['"]?([^'")]+)['"]?\)/g,
				(match: string, url: string) => {
					const abs = toAbsolute(url, baseUrl);
					return abs ? `url('${abs}')` : match;
				}
			);
			el.setAttribute('style', rewritten);
		}
	});

	// Lazy-loading data attributes
	const lazyAttrs = ['data-src', 'data-lazy-src', 'data-original', 'data-lazy'];
	for (const attr of lazyAttrs) {
		doc.querySelectorAll(`[${attr}]`).forEach((el) => {
			const value = el.getAttribute(attr);
			if (value) {
				const abs = toAbsolute(value, baseUrl);
				if (abs) el.setAttribute(attr, abs);
			}
		});
	}
}

// High-level HTML processor

/**
 * Process raw captured HTML so it can be safely rendered in an iframe.
 *
 * 1. Parses the raw HTML string into a Document.
 * 2. Injects / updates a `<base>` tag so relative URLs resolve correctly.
 * 3. Rewrites remaining relative URLs (src, srcset, link href, inline
 *    styles, lazy-load attributes) to absolute URLs.
 * 4. Serialises the document back to an HTML string.
 *
 * If no `sourceUrl` is provided the HTML is returned unchanged (no URL
 * rewriting is possible without a base).
 */
export function processHtml(rawHtml: string, sourceUrl?: string): string {
	if (!sourceUrl) return rawHtml;

	const baseUrl = getBaseUrl(sourceUrl);
	if (!baseUrl) return rawHtml;

	const parser = new DOMParser();
	const doc = parser.parseFromString(rawHtml, 'text/html');

	// Inject <base> tag
	injectBaseTag(doc, sourceUrl);

	// Rewrite all relative URLs to absolute
	rewriteRelativeUrls(doc, baseUrl);

	return doc.documentElement.outerHTML;
}
