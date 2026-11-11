import { gsap } from 'gsap';
import { ANIMATION_PRESETS } from '$lib/utils/animations';
import type { Action } from 'svelte/action';

/**
 * Svelte action that stagger-animates direct children of the target element on mount.
 * Uses GSAP with ANIMATION_PRESETS for consistent motion design.
 * Skips entirely under prefers-reduced-motion.
 */
export const pageEntrance: Action = (node: HTMLElement) => {
	// Skip if user prefers reduced motion
	if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
		return;
	}

	const children = Array.from(node.children) as HTMLElement[];
	if (children.length === 0) return;

	gsap.set(children, {
		opacity: 0,
		y: 24
	});

	// Animate in with stagger
	gsap.to(children, {
		opacity: 1,
		y: 0,
		duration: ANIMATION_PRESETS.duration.normal,
		ease: ANIMATION_PRESETS.easing.smooth,
		stagger: 0.08,
		delay: 0.05
	});

	return {
		destroy() {
			gsap.killTweensOf(children);
		}
	};
};
