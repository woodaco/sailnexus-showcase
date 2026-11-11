<script lang="ts">
	import { mode, toggleMode } from 'mode-watcher';

	let isDark = $derived(mode.current === 'dark');
	let direction: 'to-dark' | 'to-light' | null = $state(null);
	let timer: ReturnType<typeof setTimeout> | null = null;

	function handleToggle() {
		if (timer) clearTimeout(timer);
		const goingToDark = !isDark;
		direction = isDark ? 'to-light' : 'to-dark';

		const html = document.documentElement;

		// Use View Transitions API if available for buttery-smooth crossfade
		if (document.startViewTransition) {
			html.classList.add('theme-transitioning');
			const transition = document.startViewTransition(() => {
				toggleMode();
			});
			transition.finished.then(() => {
				// Keep theme-transitioning a bit longer for remaining CSS transitions
				setTimeout(() => html.classList.remove('theme-transitioning'), 400);
			});
		} else {
			// Fallback: use overlay approach for smooth transition
			html.classList.add('theme-transitioning');

			// Create a full-screen overlay that softens the flash
			const overlay = document.createElement('div');
			overlay.className = 'theme-switch-overlay';
			overlay.style.cssText = `
				position: fixed; inset: 0; z-index: 99999;
				pointer-events: none;
				background: ${goingToDark ? 'hsl(215 28% 14%)' : 'hsl(214 25% 90%)'};
				opacity: 0;
				transition: opacity 400ms ease;
			`;
			document.body.appendChild(overlay);

			// Fade in overlay
			requestAnimationFrame(() => {
				overlay.style.opacity = '0.6';

				// Toggle theme while overlay is visible
				setTimeout(() => {
					toggleMode();

					// Fade out overlay after theme switch
					setTimeout(() => {
						overlay.style.opacity = '0';
						overlay.addEventListener('transitionend', () => overlay.remove());
						// Safety cleanup
						setTimeout(() => overlay.remove(), 500);
					}, 100);
				}, 300);
			});
		}

		timer = setTimeout(() => {
			direction = null;
			html.classList.remove('theme-transitioning');
		}, 1200);
	}
</script>

<!-- Nautical Horizon Day/Night Toggle -->
<div
	class="theme-toggle-wrapper"
	class:is-dark={isDark}
	class:to-dark={direction === 'to-dark'}
	class:to-light={direction === 'to-light'}
>
	<button type="button"
		onclick={handleToggle}
		class="theme-toggle-pill"
		class:dark={isDark}
		aria-label={isDark ? 'Switch to light mode' : 'Switch to dark mode'}
		title={isDark ? 'Switch to day' : 'Switch to night'}
	>
		<!-- Sky layers -->
		<div class="layer layer-day-sky" aria-hidden="true"></div>
		<div class="layer layer-night-sky" aria-hidden="true"></div>

		<!-- Ocean layers -->
		<div class="layer layer-day-ocean" aria-hidden="true"></div>
		<div class="layer layer-night-ocean" aria-hidden="true"></div>

		<!-- Mini waves at the horizon -->
		<div class="mini-waves" aria-hidden="true">
			<svg class="mini-wave mini-wave-back" viewBox="0 0 120 8" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
				<path d="M0,4 C10,2 20,6 30,3.5 C40,1 50,6 60,4 C70,2 80,6 90,3.5 C100,1 110,6 120,4 L120,8 L0,8 Z" fill="currentColor"/>
			</svg>
			<svg class="mini-wave mini-wave-front" viewBox="0 0 120 8" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
				<path d="M0,5 C10,3.5 20,6.5 30,4.5 C40,2.5 50,6.5 60,5 C70,3.5 80,6.5 90,4.5 C100,2.5 110,6.5 120,5 L120,8 L0,8 Z" fill="currentColor"/>
			</svg>
		</div>

		<!-- Horizon glow (sunset/sunrise flash on toggle) -->
		<div class="horizon-glow" aria-hidden="true"></div>

		<!-- Clouds (light mode) -->
		<div class="clouds" aria-hidden="true">
			<span class="cloud cloud-1"></span>
			<span class="cloud cloud-2"></span>
		</div>

		<!-- Stars (dark mode) -->
		<div class="stars" aria-hidden="true">
			<span class="star" style="top:4px;left:36px;animation-delay:0s;"></span>
			<span class="star" style="top:9px;left:44px;animation-delay:0.5s;"></span>
			<span class="star" style="top:3px;left:30px;animation-delay:1.0s;"></span>
			<span class="star" style="top:11px;left:52px;animation-delay:1.5s;"></span>
			<span class="star" style="top:5px;left:40px;animation-delay:2.0s;"></span>
			<span class="star" style="top:13px;left:34px;animation-delay:0.3s;"></span>
			<span class="star" style="top:7px;left:56px;animation-delay:0.8s;"></span>
			<span class="star star-lg" style="top:6px;left:48px;animation-delay:1.3s;"></span>
		</div>

		<!-- Single sliding orb with sun/moon faces -->
		<div class="orb" aria-hidden="true">
			<div class="orb-sun"></div>
			<div class="orb-moon">
				<span class="crater" style="top:5px;left:7px;width:5px;height:5px;"></span>
				<span class="crater" style="top:11px;left:4px;width:3px;height:3px;"></span>
				<span class="crater" style="top:8px;left:13px;width:3px;height:3px;"></span>
			</div>
		</div>
	</button>

	<span class="toggle-label" aria-hidden="true">{isDark ? 'Night' : 'Day'}</span>
</div>

<style>
	.theme-toggle-wrapper {
		display: flex;
		flex-direction: column;
		align-items: center;
		gap: 2px;
		flex-shrink: 0;
	}

	.toggle-label {
		font-size: 9px;
		font-weight: 600;
		letter-spacing: 0.06em;
		text-transform: uppercase;
		color: var(--color-neutral-400);
		line-height: 1;
		user-select: none;
	}

	.is-dark .toggle-label {
		color: var(--color-neutral-500);
	}

	/* Main pill container */
	.theme-toggle-pill {
		position: relative;
		width: 72px;
		height: 36px;
		border-radius: 9999px;
		overflow: hidden;
		cursor: pointer;
		border: 1.5px solid rgba(255, 255, 255, 0.35);
		box-shadow:
			0 2px 10px rgba(0, 0, 0, 0.15),
			inset 0 1px 0 rgba(255, 255, 255, 0.15);
		flex-shrink: 0;
		padding: 0;
		background: transparent;
	}

	.theme-toggle-pill:hover {
		box-shadow:
			0 3px 14px rgba(0, 0, 0, 0.25),
			inset 0 1px 0 rgba(255, 255, 255, 0.2);
		transform: scale(1.05);
	}

	.theme-toggle-pill:active {
		transform: scale(0.97);
	}

	.theme-toggle-pill:focus-visible {
		outline: 2px solid hsl(var(--ring));
		outline-offset: 2px;
	}

	.theme-toggle-pill.dark {
		border-color: rgba(100, 130, 200, 0.4);
		box-shadow:
			0 2px 10px rgba(0, 0, 50, 0.3),
			inset 0 1px 0 rgba(100, 130, 200, 0.15);
	}

	/* Shared layer positioning */
	.layer {
		position: absolute;
		inset: 0;
		pointer-events: none;
	}

	/* Day sky */
	.layer-day-sky {
		background: linear-gradient(180deg, #87CEEB 0%, #B0E0E6 50%, #E0F0FF 100%);
		opacity: 1;
	}
	.dark .layer-day-sky { opacity: 0; }

	/* Night sky */
	.layer-night-sky {
		background: linear-gradient(180deg, #0a1628 0%, #152042 50%, #0f1b3d 100%);
		opacity: 0;
	}
	.dark .layer-night-sky { opacity: 1; }

	/* Day ocean */
	.layer-day-ocean {
		top: 60%;
		background: linear-gradient(180deg, #4A90D9 0%, #2E6BB0 100%);
		opacity: 1;
		z-index: 2;
	}
	.dark .layer-day-ocean { opacity: 0; }

	/* Night ocean */
	.layer-night-ocean {
		top: 60%;
		background: linear-gradient(180deg, #0a1628 0%, #050d17 100%);
		opacity: 0;
		z-index: 2;
	}
	.dark .layer-night-ocean { opacity: 1; }

	/* Horizon glow - sunset/sunrise flash during toggle */
	.horizon-glow {
		position: absolute;
		left: 10%;
		right: 10%;
		top: 45%;
		height: 35%;
		z-index: 3;
		opacity: 0;
		pointer-events: none;
		border-radius: 50%;
	}

	.to-dark .horizon-glow {
		background: radial-gradient(ellipse at center, rgba(255, 100, 0, 0.6) 0%, rgba(255, 60, 0, 0.2) 50%, transparent 100%);
		animation: horizon-flash 0.9s ease-out forwards;
	}

	.to-light .horizon-glow {
		background: radial-gradient(ellipse at center, rgba(255, 210, 50, 0.5) 0%, rgba(255, 180, 20, 0.2) 50%, transparent 100%);
		animation: horizon-flash 0.9s ease-out forwards;
	}

	/* Clouds */
	.clouds {
		position: absolute;
		inset: 0;
		opacity: 1;
		z-index: 3;
		pointer-events: none;
	}
	.dark .clouds { opacity: 0; }

	.cloud {
		position: absolute;
		background: rgba(255, 255, 255, 0.75);
		border-radius: 9999px;
		animation: cloud-drift 20s ease-in-out infinite;
	}

	.cloud-1 {
		width: 14px;
		height: 5px;
		top: 7px;
		left: 36px;
		animation-delay: -5s;
	}

	.cloud-2 {
		width: 10px;
		height: 4px;
		top: 14px;
		left: 48px;
		animation-delay: -12s;
	}

	/* Stars */
	.stars {
		position: absolute;
		inset: 0;
		opacity: 0;
		z-index: 3;
		pointer-events: none;
	}
	.dark .stars { opacity: 1; }

	.star {
		position: absolute;
		width: 2px;
		height: 2px;
		background: #fff;
		border-radius: 50%;
		box-shadow: 0 0 3px rgba(255, 255, 255, 0.8);
		animation: twinkle 3s ease-in-out infinite;
	}

	.star-lg {
		width: 3px;
		height: 3px;
		box-shadow: 0 0 5px rgba(255, 255, 255, 0.9);
	}

	/* Sliding orb container */
	.orb {
		position: absolute;
		width: 22px;
		height: 22px;
		border-radius: 50%;
		top: 7px;
		left: 5px;
		z-index: 5;
	}

	.dark .orb {
		left: 46px;
	}

	/* Sun visual */
	.orb-sun {
		position: absolute;
		inset: 0;
		border-radius: 50%;
		background: linear-gradient(135deg, #FFD700 0%, #FF8C00 100%);
		box-shadow:
			0 0 10px rgba(255, 200, 0, 0.6),
			0 0 20px rgba(255, 160, 0, 0.3);
		opacity: 1;
		animation: sun-pulse 3s ease-in-out infinite;
	}

	.dark .orb-sun {
		opacity: 0;
		animation: none;
	}

	/* Moon visual */
	.orb-moon {
		position: absolute;
		inset: 0;
		border-radius: 50%;
		background: linear-gradient(135deg, #E8E8F0 0%, #C8C8D8 100%);
		box-shadow:
			0 0 8px rgba(180, 190, 255, 0.4),
			0 0 16px rgba(180, 190, 255, 0.2);
		opacity: 0;
	}

	.dark .orb-moon {
		opacity: 1;
	}

	.crater {
		position: absolute;
		background: rgba(150, 150, 170, 0.35);
		border-radius: 50%;
	}

	/* Direction-based CSS animations — (bypass mode-watcher transition:none!important) */

	/* TO DARK */
	.to-dark .layer-day-sky     { animation: anim-fade-out 0.7s ease forwards; }
	.to-dark .layer-night-sky   { animation: anim-fade-in 0.7s ease forwards; }
	.to-dark .layer-day-ocean   { animation: anim-fade-out 0.7s ease forwards; }
	.to-dark .layer-night-ocean { animation: anim-fade-in 0.7s ease forwards; }
	.to-dark .clouds            { animation: anim-fade-out 0.5s ease forwards; }
	.to-dark .stars             { animation: anim-fade-in 0.5s ease 0.2s forwards; }
	.to-dark .orb               { animation: orb-slide-right 0.6s cubic-bezier(0.34, 1.56, 0.64, 1) forwards; }
	.to-dark .orb-sun           { animation: anim-fade-out 0.3s ease forwards; }
	.to-dark .orb-moon          { animation: anim-fade-in 0.3s ease 0.25s forwards; }

	/* TO LIGHT */
	.to-light .layer-day-sky     { animation: anim-fade-in 0.7s ease forwards; }
	.to-light .layer-night-sky   { animation: anim-fade-out 0.7s ease forwards; }
	.to-light .layer-day-ocean   { animation: anim-fade-in 0.7s ease forwards; }
	.to-light .layer-night-ocean { animation: anim-fade-out 0.7s ease forwards; }
	.to-light .clouds            { animation: anim-fade-in 0.5s ease 0.2s forwards; }
	.to-light .stars             { animation: anim-fade-out 0.5s ease forwards; }
	.to-light .orb               { animation: orb-slide-left 0.6s cubic-bezier(0.34, 1.56, 0.64, 1) forwards; }
	.to-light .orb-sun           { animation: anim-fade-in 0.3s ease 0.25s forwards; }
	.to-light .orb-moon          { animation: anim-fade-out 0.3s ease forwards; }

	/* Keyframes */
	@keyframes anim-fade-in {
		from { opacity: 0; }
		to { opacity: 1; }
	}

	@keyframes anim-fade-out {
		from { opacity: 1; }
		to { opacity: 0; }
	}

	/* Orb arcs upward at midpoint like crossing the horizon */
	@keyframes orb-slide-right {
		0%   { left: 5px;  top: 7px; }
		50%  { top: 3px; }
		100% { left: 46px; top: 7px; }
	}

	@keyframes orb-slide-left {
		0%   { left: 46px; top: 7px; }
		50%  { top: 3px; }
		100% { left: 5px;  top: 7px; }
	}

	@keyframes horizon-flash {
		0%  { opacity: 0; transform: scaleX(0.5) scaleY(0.5); }
		25% { opacity: 1; }
		100% { opacity: 0; transform: scaleX(1.5) scaleY(1.2); }
	}

	/* Mini ocean waves at horizon line */
	.mini-waves {
		position: absolute;
		left: 0;
		right: 0;
		top: 55%;
		height: 30%;
		overflow: hidden;
		pointer-events: none;
		z-index: 3;
	}

	.mini-wave {
		position: absolute;
		bottom: 0;
		left: 0;
		width: 200%;
		height: 100%;
	}

	.mini-wave-back {
		color: rgba(255, 255, 255, 0.15);
		animation: mini-wave-scroll 6s linear infinite;
	}

	.mini-wave-front {
		color: rgba(255, 255, 255, 0.25);
		animation: mini-wave-scroll 4s linear infinite reverse;
	}

	.dark .mini-wave-back {
		color: rgba(100, 150, 255, 0.12);
	}

	.dark .mini-wave-front {
		color: rgba(100, 150, 255, 0.18);
	}

	@keyframes mini-wave-scroll {
		0% { transform: translateX(0); }
		100% { transform: translateX(-50%); }
	}

	/* Reduced motion */
	@media (prefers-reduced-motion: reduce) {
		.layer, .clouds, .stars, .orb, .orb-sun, .orb-moon,
		.horizon-glow, .theme-toggle-pill {
			animation-duration: 0.01ms !important;
		}

		.star, .cloud, .mini-wave {
			animation: none !important;
		}
	}
</style>
