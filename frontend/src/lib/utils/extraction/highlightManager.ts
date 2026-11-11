/**
 * Shared highlighting utilities for DOM element discovery and visual highlighting.
 *
 * Extracted from DomReplayViewer.svelte and ExtractionComparisonView.svelte to
 * eliminate duplication and provide a single, well-tested implementation.
 *
 * All functions are pure (no Svelte dependencies) and operate on standard DOM APIs.
 */

// Types

export interface HighlightableElement {
	fieldName: string;
	cssSelector?: string | null;
	xpath?: string | null;
	extractedValue?: string | null;
	confidence?: number;
	isFlagged?: boolean;
}

export interface HighlightOptions {
	/**
	 * CSS class prefix applied to highlighted elements.
	 * Default: 'sdfi-highlight'
	 */
	prefix?: string;
}

/**
 * How a match was found. Reviewers see this in the panel so fuzzy matches
 * (text-contains) stand out from authoritative ones (data-attr / css / xpath).
 */
export type MatchStrategy =
	| 'data-attr'
	| 'css'
	| 'xpath'
	| 'text-exact'
	| 'text-direct'
	| 'text-normalized'
	| 'text-numeric'
	| 'text-contains'
	| 'composite-ancestor';

export interface MatchInfo {
	element: Element | null;
	strategy: MatchStrategy | null;
}

/**
 * Classification used in UI: `strong` shows a green check, `fuzzy` an amber
 * warning, `unmatched` a red cross. Keep this in sync with ElementsPanel.
 */
export type MatchQuality = 'strong' | 'fuzzy' | 'unmatched';

export function matchQuality(info: MatchInfo | undefined | null): MatchQuality {
	if (!info || !info.element || !info.strategy) return 'unmatched';
	switch (info.strategy) {
		case 'data-attr':
		case 'css':
		case 'xpath':
		case 'text-exact':
		case 'text-direct':
		case 'text-normalized':
			return 'strong';
		case 'text-numeric':
		case 'text-contains':
		case 'composite-ancestor':
			return 'fuzzy';
	}
}

// CSS Helpers

/**
 * Escape a string for safe use inside a CSS attribute selector value
 * (double-quoted context).  Handles backslashes and double quotes.
 */
export function safeCssAttrValue(v: string): string {
	return v.replace(/\\/g, '\\\\').replace(/"/g, '\\"');
}

// Confidence / colour helpers

/**
 * Return an rgba CSS colour string representing a confidence level.
 *
 * - >= 0.9  green
 * - >= 0.5  blue (default)
 * - < 0.5   amber
 *
 * Flagged elements always return red regardless of confidence.
 */
export function getHighlightColor(confidence: number, isFlagged = false): string {
	if (isFlagged) return 'rgba(239, 68, 68, 0.4)';
	if (confidence < 0.5) return 'rgba(251, 191, 36, 0.4)';
	if (confidence >= 0.9) return 'rgba(34, 197, 94, 0.4)';
	return 'rgba(59, 130, 246, 0.4)';
}

/**
 * Tailwind background-colour class for a confidence progress bar.
 */
export function getConfidenceBarColor(confidence: number): string {
	if (confidence >= 0.9) return 'bg-green-500';
	if (confidence >= 0.7) return 'bg-blue-500';
	if (confidence >= 0.5) return 'bg-amber-500';
	return 'bg-red-500';
}

/**
 * Tailwind text-colour class for a confidence value label.
 */
export function getConfidenceTextColor(confidence: number): string {
	if (confidence >= 0.9) return 'text-green-600';
	if (confidence >= 0.7) return 'text-blue-600';
	if (confidence >= 0.5) return 'text-amber-600';
	return 'text-red-600';
}

// Text normalisation

// Currency symbols, measurement units, punctuation that can differ between
// LLM-extracted markdown values and the raw HTML they came from.
const NORMALIZE_STRIP_RE = /[\s,_$€£¥']+/g;
const UNIT_SUFFIX_RE = /\b(ft|feet|foot|m|meters|metres|hp|kw|kg|lbs?|%)\b/gi;

/**
 * Canonicalise a display string for comparison: decode entities (done by
 * DOMParser when the source is HTML), lowercase, strip whitespace and common
 * punctuation (commas, currency symbols, underscores, apostrophes), and
 * remove trailing unit suffixes. "$174,900" and "174900" collapse to "174900".
 * "46.17 ft" and "46.17'" collapse to "46.17".
 */
export function normalizeForMatch(raw: string | null | undefined): string {
	if (!raw) return '';
	return raw
		.toLowerCase()
		.replace(UNIT_SUFFIX_RE, '')
		.replace(NORMALIZE_STRIP_RE, '')
		.trim();
}

// Element discovery

const TEXT_CONTAINER_SELECTOR = 'td, th, span, font, div, p, li, b, strong, em, a, h1, h2, h3, h4, h5, h6, dd, dt';

/**
 * Multi-strategy element finder.
 *
 * Returns a {@link MatchInfo} containing the located element (or null) and
 * the strategy that succeeded. Strategies are attempted in order of
 * authoritativeness:
 *
 *   0. `data-sdfi-field` attribute (server-injected / Python-injected)
 *   1. CSS selector
 *   2. XPath
 *   3. Text-content matching:
 *      a. Exact text
 *      b. Direct (non-child) text, preferring leaf-ish elements
 *      c. Normalised text (entity/case/whitespace/currency/unit-insensitive)
 *      d. Numeric variant matching (feet, meters, currency, etc.)
 *      e. Contains match, preferring smallest enclosing element
 */
export function findElementInDoc(
	doc: Document,
	element: {
		fieldName: string;
		cssSelector?: string | null;
		xpath?: string | null;
		extractedValue?: string | null;
	},
	usedElements?: Set<Element>
): MatchInfo {
	const used = usedElements ?? new Set<Element>();
	let targetEl: Element | null = null;

	// Strategy 0: data-sdfi-field attribute (best — injected by scraper / server).
	targetEl = doc.querySelector(`[data-sdfi-field="${safeCssAttrValue(element.fieldName)}"]`);
	if (targetEl && !used.has(targetEl)) {
		return { element: targetEl, strategy: 'data-attr' };
	}

	// Strategy 1: CSS selector.
	if (element.cssSelector) {
		try {
			targetEl = doc.querySelector(element.cssSelector);
			if (targetEl && !used.has(targetEl)) {
				return { element: targetEl, strategy: 'css' };
			}
		} catch {
			// Invalid selector — skip.
		}
	}

	// Strategy 2: XPath.
	if (element.xpath) {
		try {
			const result = doc.evaluate(
				element.xpath,
				doc,
				null,
				XPathResult.FIRST_ORDERED_NODE_TYPE,
				null
			);
			targetEl = result.singleNodeValue as Element;
			if (targetEl && !used.has(targetEl)) {
				return { element: targetEl, strategy: 'xpath' };
			}
		} catch {
			// Invalid XPath — skip.
		}
	}

	// Strategy 3: Text-content matching (multi-pass, increasingly loose).
	if (element.extractedValue) {
		const value = element.extractedValue.trim();
		if (value.length > 0 && value.length < 100) {
			const containers = Array.from(doc.querySelectorAll(TEXT_CONTAINER_SELECTOR));

			// Pass 1: Exact text match.
			for (const el of containers) {
				if (used.has(el)) continue;
				if (el.textContent?.trim() === value) {
					return { element: el, strategy: 'text-exact' };
				}
			}

			// Pass 2: Direct (own) text content match — avoids parent/child duplicates.
			for (const el of containers) {
				if (used.has(el)) continue;
				let directText = '';
				for (const child of Array.from(el.childNodes)) {
					if (child.nodeType === Node.TEXT_NODE) {
						directText += child.textContent || '';
					}
				}
				directText = directText.trim();
				if (directText === value || directText.includes(value)) {
					// Prefer leaf-ish elements: skip if a child element also contains the value.
					const childElements = Array.from(el.querySelectorAll('td, th, span, font, div'));
					let hasChildWithValue = false;
					for (const child of childElements) {
						if (child.textContent?.includes(value)) {
							hasChildWithValue = true;
							break;
						}
					}
					if (!hasChildWithValue) {
						return { element: el, strategy: 'text-direct' };
					}
				}
			}

			// Pass 3: Normalised exact match. Handles "$174,900" ↔ "174900",
			// "46.17 ft" ↔ "46.17'", HTML-entity-decoded variants, casefold.
			const valueNorm = normalizeForMatch(value);
			if (valueNorm.length >= 2) {
				let bestNormMatch: Element | null = null;
				let bestNormLen = Infinity;
				for (const el of containers) {
					if (used.has(el)) continue;
					const textNorm = normalizeForMatch(el.textContent || '');
					if (textNorm === valueNorm) {
						// Prefer smallest such element (leaf wins over wrapping container).
						const textLen = (el.textContent || '').length;
						if (textLen < bestNormLen) {
							bestNormMatch = el;
							bestNormLen = textLen;
						}
					}
				}
				if (bestNormMatch) {
					return { element: bestNormMatch, strategy: 'text-normalized' };
				}
			}

			// Pass 4: Numeric variant matching — handles LLM-extracted numbers
			// like 174900 (price) → "$174,900" or 46.17 (length) → "46.17 ft".
			const numericValue = parseFloat(value.replace(/[,$]/g, ''));
			if (!isNaN(numericValue)) {
				const intVal = Math.trunc(numericValue);
				const formatted = intVal.toLocaleString('en-US');
				const patterns: string[] = [value, String(numericValue), String(intVal)];
				if (formatted !== String(intVal)) patterns.push(formatted);
				if (numericValue >= 100) {
					patterns.push(`$${formatted}`, `$${formatted}.00`);
				}
				if (numericValue < 200) {
					patterns.push(
						`${value}'`, `${value}"`,
						`${value} ft`, `${value} feet`, `${value} m`,
						`${intVal}'`, `${intVal} ft`
					);
					if (numericValue !== intVal) {
						const oneDecimal = numericValue.toFixed(1);
						patterns.push(`${oneDecimal} ft`, `${oneDecimal}'`);
					}
				}
				patterns.push(`${value}%`, `${value} hp`, `${intVal} hp`);

				for (const el of containers) {
					if (used.has(el)) continue;
					const text = el.textContent?.trim() || '';
					for (const pattern of patterns) {
						if (text === pattern || text.toLowerCase() === pattern.toLowerCase()) {
							return { element: el, strategy: 'text-numeric' };
						}
					}
				}

				// Contains-mode numeric variants ("Year 1959").
				let bestNumericMatch: Element | null = null;
				let bestNumericLen = Infinity;
				for (const el of containers) {
					if (used.has(el)) continue;
					const text = el.textContent?.trim() || '';
					for (const pattern of patterns) {
						if (text.includes(pattern) && text.length < pattern.length * 5 && text.length < bestNumericLen) {
							bestNumericMatch = el;
							bestNumericLen = text.length;
						}
					}
				}
				if (bestNumericMatch && bestNumericLen < 100) {
					return { element: bestNumericMatch, strategy: 'text-numeric' };
				}
			}

			// Pass 5: Contains match — prefer the smallest enclosing element.
			let bestMatch: Element | null = null;
			let bestMatchLength = Infinity;
			for (const el of containers) {
				if (used.has(el)) continue;
				const text = el.textContent?.trim() || '';
				if (text.includes(value) && text.length < bestMatchLength) {
					bestMatch = el;
					bestMatchLength = text.length;
				}
			}
			if (bestMatch && bestMatchLength < 200) {
				return { element: bestMatch, strategy: 'text-contains' };
			}

			// Pass 6: Normalised contains — last-resort fuzzy match.
			if (valueNorm.length >= 3) {
				let bestFuzzy: Element | null = null;
				let bestFuzzyLen = Infinity;
				for (const el of containers) {
					if (used.has(el)) continue;
					const text = el.textContent || '';
					const textNorm = normalizeForMatch(text);
					if (textNorm.includes(valueNorm) && textNorm.length < valueNorm.length * 5 && text.length < bestFuzzyLen) {
						bestFuzzy = el;
						bestFuzzyLen = text.length;
					}
				}
				if (bestFuzzy && bestFuzzyLen < 200) {
					return { element: bestFuzzy, strategy: 'text-contains' };
				}
			}

			// Pass 7: Composite ancestor — "1973 Allegris 6/8 - 28'" never
			// lives in one node. Locate each significant token and return
			// their smallest common ancestor that isn't body/html.
			const compositeAncestor = findCompositeAncestor(doc, value, used);
			if (compositeAncestor) {
				return { element: compositeAncestor, strategy: 'composite-ancestor' };
			}
		}
	}

	return { element: null, strategy: null };
}

const COMPOSITE_SEPARATORS = /[\s\-\u2013\u2014|,/\t]+/;

function findCompositeAncestor(doc: Document, value: string, used: Set<Element>): Element | null {
	const tokens = Array.from(new Set(
		value.split(COMPOSITE_SEPARATORS)
			.map(t => t.replace(/^["'.]+|["'.]+$/g, '').trim())
			.filter(t => t.length >= 3 || (t.length > 0 && /^\d/.test(t)))
	));
	if (tokens.length < 2) return null;

	const containers = Array.from(doc.querySelectorAll(TEXT_CONTAINER_SELECTOR));
	const located: Element[] = [];

	for (const tok of tokens) {
		const tokNorm = normalizeForMatch(tok);
		if (tokNorm.length < 2) continue;
		let best: Element | null = null;
		let bestLen = Infinity;
		for (const el of containers) {
			if (used.has(el)) continue;
			const text = el.textContent?.trim() || '';
			if (!text || text.length > 120) continue;
			const textNorm = normalizeForMatch(text);
			if (textNorm.length === 0) continue;
			if (textNorm === tokNorm || textNorm.includes(tokNorm)) {
				if (text.length < bestLen) {
					best = el;
					bestLen = text.length;
				}
			}
		}
		if (best) located.push(best);
	}

	if (located.length < 2) return null;

	const ancestors = (el: Element): Element[] => {
		const chain: Element[] = [];
		let cur: Element | null = el;
		while (cur) {
			chain.push(cur);
			cur = cur.parentElement;
		}
		return chain;
	};

	const firstChain = ancestors(located[0]);
	const others = located.slice(1).map(ancestors).map(c => new Set(c));
	for (const anc of firstChain) {
		const tag = anc.tagName.toLowerCase();
		if (tag === 'body' || tag === 'html') continue;
		if (others.every(set => set.has(anc))) {
			return anc;
		}
	}
	return null;
}

// Style injection

/**
 * Inject the standard set of highlight CSS classes into a document's `<head>`.
 *
 * The injected stylesheet includes:
 *   - Base highlight (.sdfi-highlight)
 *   - Confidence variants (high / low / flagged)
 *   - Hover and selected interactive states with animations
 *   - Field name label positioning
 *   - Comparison-view specific classes (.sdfi-comparison-highlight-*)
 */
export function injectHighlightStyles(doc: Document): void {
	const styleEl = doc.createElement('style');
	styleEl.setAttribute('data-sdfi-highlights', 'true');
	styleEl.textContent = `
		/* Base highlight (DomReplayViewer style) */
		.sdfi-highlight {
			outline: 2px solid #3b82f6 !important;
			outline-offset: 2px !important;
			background-color: rgba(59, 130, 246, 0.1) !important;
			transition: all 0.15s ease-out !important;
		}
		.sdfi-highlight-flagged {
			outline-color: #ef4444 !important;
			background-color: rgba(239, 68, 68, 0.1) !important;
		}
		.sdfi-highlight-low-confidence {
			outline-color: #f59e0b !important;
			background-color: rgba(251, 191, 36, 0.1) !important;
		}
		.sdfi-highlight-high-confidence {
			outline-color: #22c55e !important;
			background-color: rgba(34, 197, 94, 0.1) !important;
		}
		.sdfi-highlight-fuzzy {
			outline-color: #f59e0b !important;
			outline-style: dashed !important;
			background-color: rgba(245, 158, 11, 0.08) !important;
		}

		/* Hover state */
		.sdfi-highlight-hover {
			outline: 4px solid #f97316 !important;
			outline-offset: 4px !important;
			background-color: rgba(249, 115, 22, 0.3) !important;
			animation: sdfi-pulse 0.6s ease-in-out infinite !important;
			z-index: 9998 !important;
			position: relative !important;
		}

		/* Selected state */
		.sdfi-highlight-selected {
			outline: 5px solid #ec4899 !important;
			outline-offset: 5px !important;
			background-color: rgba(236, 72, 153, 0.35) !important;
			box-shadow: 0 0 25px rgba(236, 72, 153, 0.6), inset 0 0 10px rgba(236, 72, 153, 0.2) !important;
			z-index: 9999 !important;
			position: relative !important;
		}

		/* Pulse animation */
		@keyframes sdfi-pulse {
			0%, 100% {
				outline-color: #f97316;
				outline-width: 4px;
			}
			50% {
				outline-color: #fb923c;
				outline-width: 6px;
			}
		}

		/* Field name label */
		.sdfi-field-label {
			position: absolute !important;
			top: -24px !important;
			left: 0 !important;
			background: linear-gradient(135deg, #3b82f6, #2563eb) !important;
			color: white !important;
			font-size: 11px !important;
			font-weight: 600 !important;
			padding: 2px 8px !important;
			border-radius: 4px !important;
			white-space: nowrap !important;
			z-index: 10000 !important;
			box-shadow: 0 2px 4px rgba(0,0,0,0.2) !important;
			pointer-events: none !important;
		}

		/* Comparison-view variants */
		.sdfi-comparison-highlight {
			outline: 3px solid #3b82f6 !important;
			outline-offset: 2px !important;
			background-color: rgba(59, 130, 246, 0.15) !important;
			position: relative !important;
		}
		.sdfi-comparison-highlight-selected {
			outline: 4px solid #ec4899 !important;
			outline-offset: 3px !important;
			background-color: rgba(236, 72, 153, 0.25) !important;
			box-shadow: 0 0 20px rgba(236, 72, 153, 0.4) !important;
			z-index: 9999 !important;
		}
		.sdfi-comparison-highlight-matched {
			outline-color: #22c55e !important;
			background-color: rgba(34, 197, 94, 0.15) !important;
		}
		.sdfi-comparison-highlight-mismatch {
			outline-color: #ef4444 !important;
			background-color: rgba(239, 68, 68, 0.15) !important;
		}
		.sdfi-comparison-highlight-low-conf {
			outline-color: #f59e0b !important;
			background-color: rgba(245, 158, 11, 0.15) !important;
		}
		.sdfi-field-badge {
			position: absolute !important;
			top: -22px !important;
			left: 0 !important;
			background: linear-gradient(135deg, #3b82f6, #1d4ed8) !important;
			color: white !important;
			font-size: 10px !important;
			font-weight: 600 !important;
			padding: 2px 6px !important;
			border-radius: 3px !important;
			white-space: nowrap !important;
			z-index: 10000 !important;
			box-shadow: 0 2px 4px rgba(0,0,0,0.2) !important;
		}
	`;
	doc.head?.appendChild(styleEl);
}

// Bulk highlighting

/**
 * Find and highlight all provided elements inside a parsed document.
 *
 * Returns a `Map<string, MatchInfo>` keyed by `fieldName` describing which
 * strategy located each element (or `null` strategy + `null` element when
 * unmatched). Callers use {@link matchQuality} to classify strong/fuzzy/unmatched.
 *
 * The `options.prefix` controls which CSS class family is applied:
 *   - `'sdfi-highlight'` (default) — used by DomReplayViewer
 *   - `'sdfi-comparison-highlight'` — used by ExtractionComparisonView
 */
export function highlightElements(
	doc: Document,
	elements: HighlightableElement[],
	options?: HighlightOptions
): Map<string, MatchInfo> {
	const prefix = options?.prefix ?? 'sdfi-highlight';
	const isComparison = prefix === 'sdfi-comparison-highlight';

	const results = new Map<string, MatchInfo>();
	const usedElements = new Set<Element>();

	for (const element of elements) {
		const match = findElementInDoc(doc, element, usedElements);
		const targetEl = match.element;

		if (targetEl && targetEl instanceof Element) {
			usedElements.add(targetEl);
			targetEl.classList.add(prefix);
			targetEl.setAttribute('data-sdfi-field', element.fieldName);

			const confidence = element.confidence ?? 0;
			const isFuzzy = match.strategy === 'text-numeric' || match.strategy === 'text-contains';

			if (isComparison) {
				if (confidence >= 0.9) {
					targetEl.classList.add('sdfi-comparison-highlight-matched');
				} else if (confidence < 0.5) {
					targetEl.classList.add('sdfi-comparison-highlight-low-conf');
				}
				if (element.isFlagged) {
					targetEl.classList.add('sdfi-comparison-highlight-mismatch');
				}
			} else {
				if (element.isFlagged) {
					targetEl.classList.add('sdfi-highlight-flagged');
				} else if (isFuzzy) {
					targetEl.classList.add('sdfi-highlight-fuzzy');
				} else if (confidence < 0.5) {
					targetEl.classList.add('sdfi-highlight-low-confidence');
				} else if (confidence >= 0.9) {
					targetEl.classList.add('sdfi-highlight-high-confidence');
				}
			}
		}

		results.set(element.fieldName, match);
	}

	return results;
}

// Highlight removal

/**
 * Remove all injected highlight classes and the injected stylesheet from a
 * document, restoring the DOM to its pre-highlighted state.
 */
export function clearHighlights(doc: Document): void {
	// Remove the injected stylesheet
	const styleEl = doc.querySelector('style[data-sdfi-highlights]');
	if (styleEl) {
		styleEl.remove();
	}

	const classes = [
		'sdfi-highlight',
		'sdfi-highlight-flagged',
		'sdfi-highlight-low-confidence',
		'sdfi-highlight-high-confidence',
		'sdfi-highlight-fuzzy',
		'sdfi-highlight-hover',
		'sdfi-highlight-selected',
		'sdfi-comparison-highlight',
		'sdfi-comparison-highlight-selected',
		'sdfi-comparison-highlight-matched',
		'sdfi-comparison-highlight-mismatch',
		'sdfi-comparison-highlight-low-conf'
	];

	for (const cls of classes) {
		doc.querySelectorAll(`.${cls}`).forEach((el) => {
			el.classList.remove(cls);
		});
	}
}
