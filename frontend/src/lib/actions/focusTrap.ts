/**
 * Svelte action that traps Tab/Shift-Tab focus within the host element while
 * `enabled` is true. On enable it focuses the first focusable descendant (or
 * the host itself if none). On disable it restores focus to whatever element
 * was focused before activation (typically the trigger).
 *
 * Usage:
 *   <div use:focusTrap={enabled}>...</div>
 *
 * Pair with your own Escape + outside-click handlers — this action only
 * handles focus containment + restoration.
 */

const FOCUSABLE_SELECTOR = [
	'a[href]',
	'area[href]',
	'button:not([disabled])',
	'input:not([disabled]):not([type="hidden"])',
	'select:not([disabled])',
	'textarea:not([disabled])',
	'iframe',
	'object',
	'embed',
	'[contenteditable="true"]',
	'[tabindex]:not([tabindex="-1"])'
].join(',');

function getFocusable(container: HTMLElement): HTMLElement[] {
	return Array.from(container.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)).filter(
		(el) => !el.hasAttribute('disabled') && el.getAttribute('aria-hidden') !== 'true' && el.offsetParent !== null
	);
}

export function focusTrap(node: HTMLElement, enabled: boolean = true) {
	let active = false;
	let previouslyFocused: HTMLElement | null = null;

	function onKeydown(event: KeyboardEvent) {
		if (event.key !== 'Tab') return;
		const focusables = getFocusable(node);
		if (focusables.length === 0) {
			event.preventDefault();
			node.focus();
			return;
		}
		const first = focusables[0];
		const last = focusables[focusables.length - 1];
		const current = document.activeElement as HTMLElement | null;

		if (event.shiftKey) {
			if (current === first || !node.contains(current)) {
				event.preventDefault();
				last.focus();
			}
		} else {
			if (current === last || !node.contains(current)) {
				event.preventDefault();
				first.focus();
			}
		}
	}

	function activate() {
		if (active) return;
		active = true;
		previouslyFocused = document.activeElement as HTMLElement | null;
		// Ensure host can receive focus as a fallback target.
		if (!node.hasAttribute('tabindex')) {
			node.setAttribute('tabindex', '-1');
		}
		// Defer to next microtask so transitions/portals have mounted children.
		queueMicrotask(() => {
			if (!active) return;
			const focusables = getFocusable(node);
			(focusables[0] ?? node).focus();
		});
		node.addEventListener('keydown', onKeydown);
	}

	function deactivate() {
		if (!active) return;
		active = false;
		node.removeEventListener('keydown', onKeydown);
		const target = previouslyFocused;
		previouslyFocused = null;
		if (target && typeof target.focus === 'function' && document.contains(target)) {
			// Defer so any closing-element click handlers finish first.
			queueMicrotask(() => target.focus());
		}
	}

	if (enabled) activate();

	return {
		update(nextEnabled: boolean) {
			if (nextEnabled && !active) activate();
			else if (!nextEnabled && active) deactivate();
		},
		destroy() {
			deactivate();
		}
	};
}
