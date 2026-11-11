import { onMount } from 'svelte';

export interface ObservedSection {
	id: string;
}

interface CreateOptions {
	sections: () => ObservedSection[];
	headerOffsetPx?: number;
}

/**
 * Tracks which section anchor is currently the user's focus while they
 * scroll, and exposes a smooth-scroll helper for nav clicks. Built on
 * IntersectionObserver against the window scroller (the admin shell scrolls
 * the document, not a nested element). Handles the two extremes the observer
 * can't cleanly resolve on its own: scrolled fully to top and scrolled fully
 * to bottom.
 *
 * Why: scroll-margin-top on the section element already handles the sticky
 * header offset for click + hash navigation, so this helper only owns the
 * "highlight what's on screen" half.
 */
export function createSectionObserver({ sections, headerOffsetPx = 96 }: CreateOptions) {
	let activeSection = $state<string>(sections()[0]?.id ?? '');
	let observer: IntersectionObserver | null = null;
	let stickyAfterClick: string | null = null;
	let stickyTimer: ReturnType<typeof setTimeout> | null = null;

	function pickActive() {
		if (stickyAfterClick) {
			activeSection = stickyAfterClick;
			return;
		}

		const list = sections();
		if (list.length === 0) return;

		const scrollEl = document.scrollingElement ?? document.documentElement;
		const scrollY = window.scrollY;
		const innerHeight = window.innerHeight;
		const scrollHeight = scrollEl.scrollHeight;

		if (scrollY <= 10) {
			activeSection = list[0].id;
			return;
		}

		// At exact bottom-clamp, the page can't scroll the last section's top
		// under the active line. Treat "reached the bottom" as "user finished
		// the document" and highlight the last section.
		if (scrollHeight - scrollY - innerHeight < 4) {
			activeSection = list[list.length - 1].id;
			return;
		}

		const line = headerOffsetPx + 24;
		let best = list[0].id;
		for (const s of list) {
			const el = document.getElementById(s.id);
			if (!el) continue;
			const rect = el.getBoundingClientRect();
			if (rect.top <= line) best = s.id;
		}
		activeSection = best;
	}

	let rafQueued = false;
	function handleScroll() {
		if (rafQueued) return;
		rafQueued = true;
		requestAnimationFrame(() => {
			rafQueued = false;
			pickActive();
		});
	}

	function clearSticky() {
		stickyAfterClick = null;
		if (stickyTimer) {
			clearTimeout(stickyTimer);
			stickyTimer = null;
		}
		pickActive();
	}

	function attach() {
		const list = sections();
		observer = new IntersectionObserver(
			() => {
				// The observer is only used as a cheap trigger — geometry from
				// pickActive() owns the decision so a single rule handles both
				// "section just below header" (normal scrolling) and "page
				// can't scroll further" (last section at any visible position).
				pickActive();
			},
			{
				root: null,
				rootMargin: `-${headerOffsetPx}px 0px -40% 0px`,
				threshold: 0
			}
		);
		for (const s of list) {
			const el = document.getElementById(s.id);
			if (el) observer.observe(el);
		}
		window.addEventListener('scroll', handleScroll, { passive: true });
		// Clear the click-sticky highlight only on user-initiated scroll
		// (wheel/touch/keyboard). scrollend after a programmatic smooth-scroll
		// would clear too eagerly when the click target was a bottom-clamped
		// section that the page couldn't actually scroll into the active band.
		window.addEventListener('wheel', clearSticky, { passive: true });
		window.addEventListener('touchstart', clearSticky, { passive: true });
		window.addEventListener('keydown', onKeyDown);
		pickActive();
	}

	const scrollKeys = new Set([
		'PageDown', 'PageUp', 'ArrowDown', 'ArrowUp', 'Home', 'End', ' ', 'Spacebar'
	]);
	function onKeyDown(e: KeyboardEvent) {
		if (scrollKeys.has(e.key)) clearSticky();
	}

	function detach() {
		observer?.disconnect();
		observer = null;
		window.removeEventListener('scroll', handleScroll);
		window.removeEventListener('wheel', clearSticky);
		window.removeEventListener('touchstart', clearSticky);
		window.removeEventListener('keydown', onKeyDown);
		if (stickyTimer) {
			clearTimeout(stickyTimer);
			stickyTimer = null;
		}
	}

	function scrollTo(id: string) {
		const el = document.getElementById(id);
		if (!el) return;
		activeSection = id;
		stickyAfterClick = id;
		// Safety net: even if no user-initiated scroll event ever clears the
		// sticky (e.g., user clicked, then walked away), don't leave it pinned
		// forever. 30s is long enough to honor the click but short enough that
		// a new session sees fresh state.
		if (stickyTimer) clearTimeout(stickyTimer);
		stickyTimer = setTimeout(clearSticky, 30_000);
		el.scrollIntoView({ behavior: 'smooth', block: 'start' });
	}

	onMount(() => {
		let cancelled = false;
		let attempts = 0;

		const tryAttach = () => {
			if (cancelled) return;
			const list = sections();
			const allReady = list.length > 0 && list.every((s) => document.getElementById(s.id));
			if (allReady || attempts > 60) {
				attach();
			} else {
				attempts++;
				requestAnimationFrame(tryAttach);
			}
		};

		tryAttach();

		return () => {
			cancelled = true;
			detach();
		};
	});

	return {
		get activeSection() {
			return activeSection;
		},
		scrollTo
	};
}
