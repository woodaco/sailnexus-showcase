import { describe, it, expect, beforeEach } from 'vitest';
import {
	safeCssAttrValue,
	findElementInDoc,
	getHighlightColor,
	getConfidenceBarColor,
	getConfidenceTextColor,
	highlightElements,
	injectHighlightStyles,
	clearHighlights
} from '../highlightManager';

describe('highlightManager', () => {
	describe('safeCssAttrValue', () => {
		it('escapes backslashes', () => {
			expect(safeCssAttrValue('path\\to')).toBe('path\\\\to');
		});

		it('escapes double quotes', () => {
			expect(safeCssAttrValue('he said "hello"')).toBe('he said \\"hello\\"');
		});

		it('handles clean strings unchanged', () => {
			expect(safeCssAttrValue('price')).toBe('price');
		});

		it('handles empty string', () => {
			expect(safeCssAttrValue('')).toBe('');
		});

		it('escapes both backslashes and quotes together', () => {
			expect(safeCssAttrValue('a\\"b')).toBe('a\\\\\\"b');
		});
	});

	describe('getHighlightColor', () => {
		it('returns green for high confidence (>= 0.9)', () => {
			expect(getHighlightColor(0.95)).toBe('rgba(34, 197, 94, 0.4)');
			expect(getHighlightColor(0.9)).toBe('rgba(34, 197, 94, 0.4)');
		});

		it('returns blue for medium confidence (0.5 - 0.89)', () => {
			expect(getHighlightColor(0.75)).toBe('rgba(59, 130, 246, 0.4)');
			expect(getHighlightColor(0.5)).toBe('rgba(59, 130, 246, 0.4)');
		});

		it('returns amber for low confidence (< 0.5)', () => {
			expect(getHighlightColor(0.3)).toBe('rgba(251, 191, 36, 0.4)');
			expect(getHighlightColor(0.0)).toBe('rgba(251, 191, 36, 0.4)');
		});

		it('returns red when flagged regardless of confidence', () => {
			expect(getHighlightColor(0.99, true)).toBe('rgba(239, 68, 68, 0.4)');
			expect(getHighlightColor(0.1, true)).toBe('rgba(239, 68, 68, 0.4)');
		});
	});

	describe('getConfidenceBarColor', () => {
		it('returns green for high confidence (>= 0.9)', () => {
			expect(getConfidenceBarColor(0.95)).toBe('bg-green-500');
			expect(getConfidenceBarColor(0.9)).toBe('bg-green-500');
		});

		it('returns blue for good confidence (0.7 - 0.89)', () => {
			expect(getConfidenceBarColor(0.75)).toBe('bg-blue-500');
			expect(getConfidenceBarColor(0.7)).toBe('bg-blue-500');
		});

		it('returns amber for medium confidence (0.5 - 0.69)', () => {
			expect(getConfidenceBarColor(0.55)).toBe('bg-amber-500');
			expect(getConfidenceBarColor(0.5)).toBe('bg-amber-500');
		});

		it('returns red for low confidence (< 0.5)', () => {
			expect(getConfidenceBarColor(0.3)).toBe('bg-red-500');
			expect(getConfidenceBarColor(0.0)).toBe('bg-red-500');
		});

		it('handles boundary values correctly', () => {
			expect(getConfidenceBarColor(0.49)).toBe('bg-red-500');
			expect(getConfidenceBarColor(0.69)).toBe('bg-amber-500');
			expect(getConfidenceBarColor(0.89)).toBe('bg-blue-500');
		});
	});

	describe('getConfidenceTextColor', () => {
		it('returns green for high confidence (>= 0.9)', () => {
			expect(getConfidenceTextColor(0.95)).toBe('text-green-600');
		});

		it('returns blue for good confidence (0.7 - 0.89)', () => {
			expect(getConfidenceTextColor(0.75)).toBe('text-blue-600');
		});

		it('returns amber for medium confidence (0.5 - 0.69)', () => {
			expect(getConfidenceTextColor(0.55)).toBe('text-amber-600');
		});

		it('returns red for low confidence (< 0.5)', () => {
			expect(getConfidenceTextColor(0.3)).toBe('text-red-600');
		});
	});

	describe('findElementInDoc', () => {
		function createDoc(html: string): Document {
			const parser = new DOMParser();
			return parser.parseFromString(html, 'text/html');
		}

		it('finds element by data-sdfi-field attribute (strategy 0)', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');
			const { element, strategy } = findElementInDoc(doc, { fieldName: 'price' });
			expect(element).not.toBeNull();
			expect(element?.textContent).toBe('$250,000');
			expect(strategy).toBe('data-attr');
		});

		it('finds element by CSS selector (strategy 1)', () => {
			const doc = createDoc('<div class="boat-price">$250,000</div>');
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'price',
				cssSelector: '.boat-price'
			});
			expect(element).not.toBeNull();
			expect(element?.textContent).toBe('$250,000');
			expect(strategy).toBe('css');
		});

		// Note: XPath (strategy 2) is not testable in happy-dom as it lacks
		// document.evaluate support. The implementation gracefully catches the
		// error and falls through to subsequent strategies.

		it('finds element by exact text content match (text-exact)', () => {
			const doc = createDoc('<div><span>Beneteau</span><span>Other</span></div>');
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'make',
				extractedValue: 'Beneteau'
			});
			expect(element).not.toBeNull();
			expect(element?.textContent).toBe('Beneteau');
			expect(strategy).toBe('text-exact');
		});

		it('matches normalised values: $174,900 ↔ 174900', () => {
			const doc = createDoc('<span>$174,900</span>');
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'price',
				extractedValue: '174900'
			});
			expect(element).not.toBeNull();
			expect(strategy).toBe('text-normalized');
		});

		it("matches normalised length: 46.17 ft ↔ 46.17'", () => {
			const doc = createDoc("<span>46.17'</span>");
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'length_overall',
				extractedValue: '46.17 ft'
			});
			expect(element).not.toBeNull();
			expect(strategy).toBe('text-normalized');
		});

		it('finds element by direct text match when value is a substring of direct text', () => {
			const doc = createDoc('<span>Price: $50,000 USD</span>');
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'price',
				extractedValue: '$50,000'
			});
			expect(element).not.toBeNull();
			// Direct-text pass is more authoritative than pure contains; it
			// matches when the value appears in the element's own text nodes
			// without requiring a child element to hold it.
			expect(strategy).toBe('text-direct');
		});

		it('falls through to text-contains when value only appears inside a child', () => {
			const doc = createDoc('<div><em>Price:</em> <span>buy a boat for $50,000 today</span></div>');
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'price',
				extractedValue: '$50,000'
			});
			expect(element).not.toBeNull();
			expect(['text-contains', 'text-direct']).toContain(strategy);
		});

		it('prefers smaller elements for contains match', () => {
			const doc = createDoc(`
				<div><span>Price: $50,000</span></div>
			`);
			const { element } = findElementInDoc(doc, {
				fieldName: 'price',
				extractedValue: '$50,000'
			});
			expect(element).not.toBeNull();
			expect(element?.tagName.toLowerCase()).toBe('span');
		});

		it('returns null element and null strategy when not found', () => {
			const doc = createDoc('<div>Nothing here</div>');
			const { element, strategy } = findElementInDoc(doc, {
				fieldName: 'nonexistent',
				cssSelector: '.does-not-exist'
			});
			expect(element).toBeNull();
			expect(strategy).toBeNull();
		});

		it('returns null for invalid CSS selector', () => {
			const doc = createDoc('<div>test</div>');
			const { element } = findElementInDoc(doc, {
				fieldName: 'test',
				cssSelector: '[[[invalid'
			});
			expect(element).toBeNull();
		});

		it('skips already-used elements', () => {
			const doc = createDoc('<span>Beneteau</span>');
			const el = doc.querySelector('span')!;
			const used = new Set<Element>([el]);

			const { element } = findElementInDoc(
				doc,
				{
					fieldName: 'make',
					extractedValue: 'Beneteau'
				},
				used
			);
			expect(element).toBeNull();
		});

		it('skips used elements in data-sdfi-field strategy', () => {
			const doc = createDoc('<div data-sdfi-field="price">$100</div>');
			const el = doc.querySelector('[data-sdfi-field="price"]')!;
			const used = new Set<Element>([el]);

			const { element } = findElementInDoc(doc, { fieldName: 'price' }, used);
			expect(element).toBeNull();
		});

		it('skips text values that are too long (>= 100 chars)', () => {
			const longValue = 'A'.repeat(100);
			const doc = createDoc(`<span>${longValue}</span>`);
			const { element } = findElementInDoc(doc, {
				fieldName: 'description',
				extractedValue: longValue
			});
			expect(element).toBeNull();
		});

		it('handles numeric variant matching', () => {
			const doc = createDoc("<span>42'</span>");
			const { element } = findElementInDoc(doc, {
				fieldName: 'length',
				extractedValue: '42'
			});
			expect(element).not.toBeNull();
		});

		it('falls back through strategies in order', () => {
			const doc = createDoc(`
				<div class="wrong-class">Wrong</div>
				<span>Beneteau</span>
			`);
			const { element } = findElementInDoc(doc, {
				fieldName: 'make',
				cssSelector: '.nonexistent',
				xpath: '//div[@id="nonexistent"]',
				extractedValue: 'Beneteau'
			});
			expect(element).not.toBeNull();
			expect(element?.textContent).toBe('Beneteau');
		});
	});

	describe('injectHighlightStyles', () => {
		function createDoc(): Document {
			const parser = new DOMParser();
			return parser.parseFromString('<html><head></head><body></body></html>', 'text/html');
		}

		it('injects a style element into the document head', () => {
			const doc = createDoc();
			injectHighlightStyles(doc);
			const styleEl = doc.querySelector('style[data-sdfi-highlights]');
			expect(styleEl).not.toBeNull();
		});

		it('includes base highlight class in injected styles', () => {
			const doc = createDoc();
			injectHighlightStyles(doc);
			const styleEl = doc.querySelector('style[data-sdfi-highlights]');
			expect(styleEl?.textContent).toContain('.sdfi-highlight');
		});

		it('includes comparison highlight classes', () => {
			const doc = createDoc();
			injectHighlightStyles(doc);
			const styleEl = doc.querySelector('style[data-sdfi-highlights]');
			expect(styleEl?.textContent).toContain('.sdfi-comparison-highlight');
		});
	});

	describe('highlightElements', () => {
		function createDoc(html: string): Document {
			const parser = new DOMParser();
			return parser.parseFromString(html, 'text/html');
		}

		it('returns map of MatchInfo describing each result', () => {
			const doc = createDoc(`
				<div data-sdfi-field="make">Beneteau</div>
				<div data-sdfi-field="model">Oceanis 45</div>
			`);

			const results = highlightElements(doc, [
				{ fieldName: 'make', confidence: 0.95 },
				{ fieldName: 'model', confidence: 0.8 },
				{ fieldName: 'missing', confidence: 0.5 }
			]);

			expect(results.get('make')?.element).not.toBeNull();
			expect(results.get('make')?.strategy).toBe('data-attr');
			expect(results.get('model')?.element).not.toBeNull();
			expect(results.get('missing')?.element).toBeNull();
			expect(results.get('missing')?.strategy).toBeNull();
		});

		it('adds sdfi-highlight class to found elements by default', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');

			highlightElements(doc, [{ fieldName: 'price', confidence: 0.95 }]);

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-highlight')).toBe(true);
		});

		it('adds high-confidence class for confidence >= 0.9', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');

			highlightElements(doc, [{ fieldName: 'price', confidence: 0.95 }]);

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-highlight-high-confidence')).toBe(true);
		});

		it('adds low-confidence class for confidence < 0.5', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');

			highlightElements(doc, [{ fieldName: 'price', confidence: 0.3 }]);

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-highlight-low-confidence')).toBe(true);
		});

		it('adds flagged class when isFlagged is true', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');

			highlightElements(doc, [{ fieldName: 'price', confidence: 0.95, isFlagged: true }]);

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-highlight-flagged')).toBe(true);
		});

		it('uses comparison prefix when specified', () => {
			const doc = createDoc('<div data-sdfi-field="make">Beneteau</div>');

			highlightElements(doc, [{ fieldName: 'make', confidence: 0.95 }], {
				prefix: 'sdfi-comparison-highlight'
			});

			const el = doc.querySelector('[data-sdfi-field="make"]');
			expect(el?.classList.contains('sdfi-comparison-highlight')).toBe(true);
			expect(el?.classList.contains('sdfi-comparison-highlight-matched')).toBe(true);
		});

		it('adds comparison mismatch class for flagged elements in comparison mode', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');

			highlightElements(doc, [{ fieldName: 'price', confidence: 0.8, isFlagged: true }], {
				prefix: 'sdfi-comparison-highlight'
			});

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-comparison-highlight-mismatch')).toBe(true);
		});

		it('adds comparison low-conf class for low confidence in comparison mode', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');

			highlightElements(doc, [{ fieldName: 'price', confidence: 0.3 }], {
				prefix: 'sdfi-comparison-highlight'
			});

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-comparison-highlight-low-conf')).toBe(true);
		});

		it('does not reuse the same DOM element for different fields', () => {
			const doc = createDoc('<span>Beneteau</span>');

			const results = highlightElements(doc, [
				{ fieldName: 'make', extractedValue: 'Beneteau' },
				{ fieldName: 'manufacturer', extractedValue: 'Beneteau' }
			]);

			expect(results.get('make')?.element).not.toBeNull();
			expect(results.get('manufacturer')?.element).toBeNull();
		});

		it('sets data-sdfi-field attribute on highlighted elements', () => {
			const doc = createDoc('<span class="boat-make">Beneteau</span>');

			highlightElements(doc, [
				{ fieldName: 'make', cssSelector: '.boat-make', confidence: 0.8 }
			]);

			const el = doc.querySelector('.boat-make');
			expect(el?.getAttribute('data-sdfi-field')).toBe('make');
		});
	});

	describe('clearHighlights', () => {
		function createDoc(html: string): Document {
			const parser = new DOMParser();
			return parser.parseFromString(html, 'text/html');
		}

		it('removes injected stylesheet', () => {
			const doc = createDoc('<html><head></head><body></body></html>');
			injectHighlightStyles(doc);
			expect(doc.querySelector('style[data-sdfi-highlights]')).not.toBeNull();

			clearHighlights(doc);
			expect(doc.querySelector('style[data-sdfi-highlights]')).toBeNull();
		});

		it('removes all highlight classes from elements', () => {
			const doc = createDoc('<div data-sdfi-field="price">$250,000</div>');
			highlightElements(doc, [{ fieldName: 'price', confidence: 0.95 }]);

			const el = doc.querySelector('[data-sdfi-field="price"]');
			expect(el?.classList.contains('sdfi-highlight')).toBe(true);

			clearHighlights(doc);
			expect(el?.classList.contains('sdfi-highlight')).toBe(false);
			expect(el?.classList.contains('sdfi-highlight-high-confidence')).toBe(false);
		});

		it('handles document with no highlights gracefully', () => {
			const doc = createDoc('<div>No highlights here</div>');
			expect(() => clearHighlights(doc)).not.toThrow();
		});
	});
});
