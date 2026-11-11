<script lang="ts">
	import { navigating } from '$app/stores';
	import { browser } from '$app/environment';

	let progress = $state(0);
	let visible = $state(false);
	let trickleTimer: ReturnType<typeof setInterval> | null = null;
	let fadeTimer: ReturnType<typeof setTimeout> | null = null;

	const prefersReducedMotion = browser
		? window.matchMedia('(prefers-reduced-motion: reduce)').matches
		: false;

	function startTrickle() {
		progress = 0;
		visible = true;

		if (fadeTimer) {
			clearTimeout(fadeTimer);
			fadeTimer = null;
		}

		if (prefersReducedMotion) {
			// Static bar at 30% for reduced motion
			progress = 30;
			return;
		}

		// Fast start, then slow toward 90%
		trickleTimer = setInterval(() => {
			if (progress < 30) {
				progress += 8;
			} else if (progress < 60) {
				progress += 3;
			} else if (progress < 80) {
				progress += 1;
			} else if (progress < 90) {
				progress += 0.3;
			}
		}, 80);
	}

	function complete() {
		if (trickleTimer) {
			clearInterval(trickleTimer);
			trickleTimer = null;
		}

		progress = 100;

		// Fade out after completing
		fadeTimer = setTimeout(() => {
			visible = false;
			progress = 0;
		}, 300);
	}

	$effect(() => {
		if ($navigating) {
			startTrickle();
		} else if (visible) {
			complete();
		}
	});
</script>

{#if visible}
	<div
		class="nav-progress-bar"
		class:nav-progress-complete={progress >= 100}
		role="progressbar"
		aria-valuenow={Math.round(progress)}
		aria-valuemin={0}
		aria-valuemax={100}
	>
		<div
			class="nav-progress-fill"
			style="transform: scaleX({progress / 100})"
		></div>
	</div>
{/if}

<style>
	.nav-progress-bar {
		position: fixed;
		top: 0;
		left: 0;
		right: 0;
		height: 3px;
		z-index: 600; /* var(--z-toast) */
		pointer-events: none;
		overflow: hidden;
	}

	.nav-progress-fill {
		width: 100%;
		height: 100%;
		background: linear-gradient(90deg, var(--color-ocean-500, #0ea5e9), var(--color-aqua-400, #22d3ee));
		transform-origin: left;
		transition: transform 80ms linear;
		box-shadow: 0 0 8px rgba(14, 165, 233, 0.5);
	}

	.nav-progress-complete .nav-progress-fill {
		transition: transform 150ms ease-out;
	}

	.nav-progress-complete {
		animation: nav-progress-fade 300ms 150ms ease-out forwards;
	}

	@keyframes nav-progress-fade {
		to { opacity: 0; }
	}

	@media (prefers-reduced-motion: reduce) {
		.nav-progress-fill {
			transition: none;
			box-shadow: none;
		}
		.nav-progress-complete {
			animation: none;
			opacity: 0;
		}
	}
</style>
