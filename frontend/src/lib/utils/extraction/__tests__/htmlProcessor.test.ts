import { describe, it, expect } from 'vitest';
import {
	getBaseUrl,
	injectBaseTag,
	rewriteRelativeUrls,
	processHtml
} from '../htmlProcessor';

describe('htmlProcessor', () => {
	describe('getBaseUrl', () => {
		it('extracts protocol and host from a full URL', () => {
			expect(getBaseUrl('https://yachtworld.com/boats/123')).toBe('https://yachtworld.com');
		});

		it('handles URLs with ports', () => {
			expect(getBaseUrl('http://localhost:3000/page')).toBe('http://localhost:3000');
		});

		it('handles URLs with query strings and fragments', () => {
			expect(getBaseUrl('https://example.com/path?foo=bar#section')).toBe(
				'https://example.com'
			);
		});

		it('handles URLs with subdomains', () => {
			expect(getBaseUrl('https://www.boats.com/page')).toBe('https://www.boats.com');
		});

		it('returns null for invalid URLs', () => {
			expect(getBaseUrl('not-a-url')).toBeNull();
		});

		it('returns null for empty string', () => {
			expect(getBaseUrl('')).toBeNull();
		});
	});

	describe('injectBaseTag', () => {
		function createDoc(html: string): Document {
			const parser = new DOMParser();
			return parser.parseFromString(html, 'text/html');
		}

		it('adds a base tag to the document head', () => {
			const doc = createDoc('<html><head></head><body></body></html>');
			injectBaseTag(doc, 'https://example.com/boats/123');

			const base = doc.querySelector('base');
			expect(base).not.toBeNull();
			expect(base?.href).toContain('example.com');
		});

		it('updates existing base tag instead of adding a new one', () => {
			const doc = createDoc(
				'<html><head><base href="http://old.com/"></head><body></body></html>'
			);
			injectBaseTag(doc, 'https://new.com/page');

			const bases = doc.querySelectorAll('base');
			expect(bases.length).toBe(1);
			expect(bases[0].href).toContain('new.com');
		});

		it('does nothing for an invalid URL', () => {
			const doc = createDoc('<html><head></head><body></body></html>');
			injectBaseTag(doc, 'not-a-url');

			const base = doc.querySelector('base');
			expect(base).toBeNull();
		});
	});

	describe('rewriteRelativeUrls', () => {
		function createDoc(html: string): Document {
			const parser = new DOMParser();
			return parser.parseFromString(html, 'text/html');
		}

		it('rewrites relative src attributes to absolute', () => {
			const doc = createDoc('<img src="/images/boat.jpg">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('src')).toBe('https://example.com/images/boat.jpg');
		});

		it('does not modify already-absolute src URLs', () => {
			const doc = createDoc('<img src="https://cdn.example.com/boat.jpg">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('src')).toBe('https://cdn.example.com/boat.jpg');
		});

		it('does not modify data: URLs', () => {
			const doc = createDoc('<img src="data:image/png;base64,abc">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('src')).toBe('data:image/png;base64,abc');
		});

		it('rewrites relative link href attributes', () => {
			// Use rel="icon" instead of "stylesheet" to avoid happy-dom trying to fetch CSS
			const doc = createDoc('<link rel="icon" href="/favicon.ico">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const link = doc.querySelector('link');
			expect(link?.getAttribute('href')).toBe('https://example.com/favicon.ico');
		});

		it('rewrites srcset entries', () => {
			const doc = createDoc('<img srcset="/img/small.jpg 300w, /img/large.jpg 600w">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			const srcset = img?.getAttribute('srcset') || '';
			expect(srcset).toContain('https://example.com/img/small.jpg');
			expect(srcset).toContain('https://example.com/img/large.jpg');
		});

		it('rewrites inline style url() references', () => {
			const doc = createDoc(
				'<div style="background: url(\'/images/bg.jpg\')">test</div>'
			);
			rewriteRelativeUrls(doc, 'https://example.com');

			const div = doc.querySelector('div');
			const style = div?.getAttribute('style') || '';
			expect(style).toContain('https://example.com/images/bg.jpg');
		});

		it('rewrites lazy-loading data attributes', () => {
			const doc = createDoc('<img data-src="/images/lazy.jpg">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('data-src')).toBe('https://example.com/images/lazy.jpg');
		});

		it('rewrites data-lazy-src attributes', () => {
			const doc = createDoc('<img data-lazy-src="/images/lazy2.jpg">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('data-lazy-src')).toBe(
				'https://example.com/images/lazy2.jpg'
			);
		});

		it('handles relative paths without leading slash', () => {
			const doc = createDoc('<img src="images/boat.jpg">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('src')).toBe('https://example.com/images/boat.jpg');
		});

		it('does nothing when baseUrl is empty', () => {
			const doc = createDoc('<img src="/images/boat.jpg">');
			rewriteRelativeUrls(doc, '');

			const img = doc.querySelector('img');
			expect(img?.getAttribute('src')).toBe('/images/boat.jpg');
		});

		it('does not modify hash-only hrefs on link elements', () => {
			const doc = createDoc('<link rel="icon" href="#x">');
			rewriteRelativeUrls(doc, 'https://example.com');

			const link = doc.querySelector('link');
			expect(link?.getAttribute('href')).toBe('#x');
		});
	});

	describe('processHtml', () => {
		it('adds base tag and rewrites URLs when sourceUrl provided', () => {
			const result = processHtml(
				'<html><head></head><body><img src="/boat.jpg"></body></html>',
				'https://example.com/page'
			);
			expect(result).toContain('<base');
			expect(result).toContain('example.com/boat.jpg');
		});

		it('returns raw HTML unchanged without sourceUrl', () => {
			const html = '<html><head></head><body>Hello</body></html>';
			const result = processHtml(html);
			expect(result).toBe(html);
		});

		it('returns raw HTML unchanged for invalid sourceUrl', () => {
			const html = '<html><head></head><body>Hello</body></html>';
			const result = processHtml(html, 'not-a-url');
			expect(result).toBe(html);
		});

		it('preserves existing content', () => {
			const html =
				'<html><head><title>Test</title></head><body><h1>Boat</h1></body></html>';
			const result = processHtml(html, 'https://example.com/page');
			expect(result).toContain('Boat');
			expect(result).toContain('Test');
		});

		it('rewrites multiple resource types in a single pass', () => {
			const html = `<html><head>
				<link rel="icon" href="/favicon.ico">
			</head><body>
				<img src="/img/boat.jpg">
				<img data-src="/img/lazy.jpg">
			</body></html>`;

			const result = processHtml(html, 'https://boats.com/listing/42');
			expect(result).toContain('https://boats.com/favicon.ico');
			expect(result).toContain('https://boats.com/img/boat.jpg');
			expect(result).toContain('https://boats.com/img/lazy.jpg');
		});
	});
});
