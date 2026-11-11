<script lang="ts">
	import { Sailboat } from '@lucide/svelte';
	import ThemeToggle from './ThemeToggle.svelte';
	import { oceanState } from '$lib/stores/oceanStore.svelte';
	import { onMount } from 'svelte';
	import { mode } from 'mode-watcher';

	let waveZone: HTMLDivElement;
	let waveBackEl: SVGSVGElement;
	let waveMidEl: SVGSVGElement;
	let waveFrontEl: SVGSVGElement;
	let bubbleContainer: HTMLDivElement;
	let spotlightEl: HTMLDivElement;
	let tintEl: HTMLDivElement;
	let waterlineEl: HTMLDivElement;

	let isDark = $derived(mode.current === 'dark');

	// Reduced motion check
	let reducedMotion = false;

	onMount(() => {
		reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

		const mql = window.matchMedia('(prefers-reduced-motion: reduce)');
		const onMotionChange = (e: MediaQueryListEvent) => { reducedMotion = e.matches; };
		mql.addEventListener('change', onMotionChange);

		if (reducedMotion) {
			// Static fallback — CSS animations handle it via the style block
			return () => { mql.removeEventListener('change', onMotionChange); };
		}

		// Remove CSS animations — JS takes over
		waveBackEl.style.animation = 'none';
		waveMidEl.style.animation = 'none';
		waveFrontEl.style.animation = 'none';

		// Wave phases (0→1, wraps)
		let phaseBack = Math.random();
		let phaseMid = Math.random();
		let phaseFront = Math.random();

		// Base durations in ms (match original CSS)
		const BASE_BACK = 18000;
		const BASE_MID = 12000;
		const BASE_FRONT = 9000;

		// Mouse proximity tracking
		let mouseX = 0;
		let mouseY = 0;
		let proximity = 0;

		const onMouseMove = (e: MouseEvent) => {
			mouseX = e.clientX;
			mouseY = e.clientY;
		};
		window.addEventListener('mousemove', onMouseMove);

		// Bubble tracking
		let bubbleCount = 0;

		let lastTime = performance.now();
		let rafId = 0;

		const tick = (now: number) => {
			const dt = Math.min(now - lastTime, 50); // cap at 50ms to avoid jumps
			lastTime = now;

			// Tick the ocean store (energy decay, tint fade)
			oceanState.tick();

			const energy = oceanState.energy;
			const speedMul = 1 + energy * 2;

			// Advance wave phases
			phaseBack += (dt / BASE_BACK) * speedMul;
			phaseMid += (dt / BASE_MID) * speedMul;
			phaseFront += (dt / BASE_FRONT) * speedMul;

			// Wrap phases
			if (phaseBack >= 1) phaseBack -= 1;
			if (phaseMid >= 1) phaseMid -= 1;
			if (phaseFront >= 1) phaseFront -= 1;

			// Apply wave positions (back & front scroll forward, mid scrolls reverse)
			waveBackEl.style.transform = `translateX(-${phaseBack * 50}%)`;
			waveMidEl.style.transform = `translateX(-${(1 - phaseMid) * 50}%)`;
			waveFrontEl.style.transform = `translateX(-${phaseFront * 50}%)`;

			// Wave amplitude — scaleY grows with energy (origin: bottom)
			const scaleY = 1 + energy * 0.08;
			waveZone.style.transform = `scaleY(${scaleY})`;

			// Tint overlay
			if (oceanState.tintColor && oceanState.tintOpacity > 0) {
				tintEl.style.background = oceanState.tintColor;
				tintEl.style.opacity = String(oceanState.tintOpacity);
			} else {
				tintEl.style.opacity = '0';
			}

			// Mouse proximity to wave zone
			if (waveZone) {
				const rect = waveZone.getBoundingClientRect();
				const dist = Math.max(0, mouseY - (rect.top - 200));
				proximity = mouseY >= rect.top - 200 && mouseY <= rect.bottom
					? 1 - Math.min(1, Math.abs(mouseY - rect.top) / 200)
					: 0;

				if (proximity > 0) {
					// Gentle energy from mouse proximity
					oceanState.pulse(proximity * 0.0003);
					// Position spotlight
					const relX = mouseX - rect.left;
					spotlightEl.style.transform = `translateX(${relX - 75}px)`;
					spotlightEl.style.opacity = String(proximity * 0.15);
				} else {
					spotlightEl.style.opacity = '0';
				}
			}

			// Waterline brightness
			const waterlineOp = 0.15 + energy * 0.35;
			waterlineEl.style.opacity = String(waterlineOp);

			// Particle bubbles
			if (energy > 0.25 && Math.random() < energy * 0.015 && bubbleCount < 8 && bubbleContainer) {
				spawnBubble();
			}

			rafId = requestAnimationFrame(tick);
		};

		function spawnBubble() {
			const bubble = document.createElement('div');
			bubble.className = 'ocean-bubble';
			const size = 3 + Math.random() * 3;
			const left = Math.random() * 100;
			const opacity = 0.2 + Math.random() * 0.2;
			const duration = 1.5 + Math.random() * 1;

			bubble.style.cssText = `
				position: absolute;
				bottom: 0;
				left: ${left}%;
				width: ${size}px;
				height: ${size}px;
				border-radius: 50%;
				background: ${isDark ? 'rgba(147, 197, 253, ' + opacity + ')' : 'rgba(255, 255, 255, ' + opacity + ')'};
				animation: bubble-rise ${duration}s ease-out forwards;
				pointer-events: none;
			`;

			bubbleCount++;
			bubbleContainer.appendChild(bubble);

			bubble.addEventListener('animationend', () => {
				bubble.remove();
				bubbleCount--;
			});
		}

		rafId = requestAnimationFrame(tick);

		return () => {
			cancelAnimationFrame(rafId);
			window.removeEventListener('mousemove', onMouseMove);
			mql.removeEventListener('change', onMotionChange);
		};
	});
</script>

<footer class="app-footer mt-auto">
	<!-- Wave zone - in normal document flow, never overlaps content above -->
	<!-- Each path tiles seamlessly: the 0-600 half is identical to the 600-1200 half -->
	<div class="wave-zone" bind:this={waveZone} aria-hidden="true">
		<svg class="wave wave-back" bind:this={waveBackEl} viewBox="0 0 1200 60" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
			<path d="M0,35 C100,18 200,50 300,28 C400,8 500,48 600,35 C700,18 800,50 900,28 C1000,8 1100,48 1200,35 L1200,60 L0,60 Z" fill="currentColor" />
		</svg>
		<svg class="wave wave-mid" bind:this={waveMidEl} viewBox="0 0 1200 60" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
			<path d="M0,32 C100,48 200,14 300,38 C400,54 500,18 600,32 C700,48 800,14 900,38 C1000,54 1100,18 1200,32 L1200,60 L0,60 Z" fill="currentColor" />
		</svg>
		<svg class="wave wave-front" bind:this={waveFrontEl} viewBox="0 0 1200 60" preserveAspectRatio="none" xmlns="http://www.w3.org/2000/svg">
			<path d="M0,42 C50,34 120,50 200,38 C300,26 400,48 500,38 C560,32 580,40 600,42 C650,34 720,50 800,38 C900,26 1000,48 1100,38 C1160,32 1180,40 1200,42 L1200,60 L0,60 Z" fill="currentColor" />
		</svg>
		<div class="wave-tint" bind:this={tintEl}></div>
		<div class="wave-spotlight" bind:this={spotlightEl}></div>
		<div class="bubble-container" bind:this={bubbleContainer}></div>
	</div>

	<!-- Footer body -->
	<div class="footer-body bg-[hsl(214_22%_88%)] dark:bg-neutral-900">
		<div class="waterline" bind:this={waterlineEl} aria-hidden="true"></div>

		<div class="container-wide py-1 px-4">
			<div class="flex flex-col sm:flex-row justify-between items-center gap-1">
				<div class="flex items-center gap-2">
					<Sailboat class="w-4 h-4 text-ocean-600 dark:text-ocean-300 flex-shrink-0" />
					<span class="text-sm text-neutral-600 dark:text-neutral-300 whitespace-nowrap">
						SailNexus &copy; {new Date().getFullYear()}
					</span>
				</div>

				<nav class="flex items-center gap-0 text-sm" aria-label="Footer navigation">
					<a href="/app/help" class="footer-link">Help</a>
					<span class="tilde-sep" style="animation-delay: 0s;" aria-hidden="true">~</span>
					<a href="/app/privacy" class="footer-link">Privacy</a>
					<span class="tilde-sep" style="animation-delay: 0.5s;" aria-hidden="true">~</span>
					<a href="/app/terms" class="footer-link">Terms</a>
				</nav>

				<div class="flex items-center gap-3">
					<ThemeToggle />
				</div>
			</div>
		</div>
	</div>
</footer>

<style>
	.app-footer {
		position: relative;
	}

	.wave-zone {
		position: absolute;
		left: 0;
		right: 0;
		bottom: 100%;
		height: 30px;
		overflow: hidden;
		pointer-events: none;
		transform-origin: bottom center;
	}

	.wave {
		position: absolute;
		bottom: 0;
		left: 0;
		width: 200%;
		height: 100%;
	}

	/* Back wave - bright ocean color, low opacity */
	.wave-back {
		color: var(--color-ocean-400, #60a5fa);
		opacity: 0.2;
		animation: wave-scroll-forward 18s linear infinite;
	}

	/* Mid wave - deeper blue, medium opacity, reverse direction */
	.wave-mid {
		color: var(--color-ocean-600, #2563eb);
		opacity: 0.35;
		animation: wave-scroll-reverse 12s linear infinite;
	}

	/* Front wave - matches footer bg, full opacity for seamless blend */
	.wave-front {
		color: hsl(214, 22%, 88%);
		opacity: 1;
		animation: wave-scroll-forward 9s linear infinite;
	}

	/* Dark mode wave colors */
	:global(.dark) .wave-back {
		color: var(--color-ocean-600, #2563eb);
		opacity: 0.15;
	}

	:global(.dark) .wave-mid {
		color: var(--color-ocean-700, #1d4ed8);
		opacity: 0.25;
	}

	:global(.dark) .wave-front {
		color: rgb(23, 23, 23);
	}

	/* CSS animation fallback for reduced-motion or initial load */
	@keyframes wave-scroll-forward {
		0% { transform: translateX(0); }
		100% { transform: translateX(-50%); }
	}

	@keyframes wave-scroll-reverse {
		0% { transform: translateX(-50%); }
		100% { transform: translateX(0); }
	}

	/* Tint overlay */
	.wave-tint {
		position: absolute;
		inset: 0;
		mix-blend-mode: overlay;
		pointer-events: none;
		opacity: 0;
		z-index: 4;
	}

	/* Mouse proximity spotlight */
	.wave-spotlight {
		position: absolute;
		top: -20px;
		width: 150px;
		height: 80px;
		border-radius: 50%;
		background: radial-gradient(ellipse, rgba(59, 130, 246, 0.12) 0%, transparent 70%);
		pointer-events: none;
		opacity: 0;
		z-index: 3;
	}

	:global(.dark) .wave-spotlight {
		background: radial-gradient(ellipse, rgba(14, 165, 233, 0.1) 0%, transparent 70%);
	}

	/* Bubble container */
	.bubble-container {
		position: absolute;
		inset: 0;
		pointer-events: none;
		z-index: 5;
	}

	/* Footer body */
	.footer-body {
		position: relative;
	}

	/* Waterline - subtle glow line at the wave/footer boundary */
	.waterline {
		height: 1px;
		background: linear-gradient(90deg, transparent 5%, rgba(59, 130, 246, 0.15) 50%, transparent 95%);
		opacity: 0.15;
	}

	:global(.dark) .waterline {
		background: linear-gradient(90deg, transparent 5%, rgba(6, 182, 212, 0.15) 50%, transparent 95%);
	}

	/* Footer links */
	.footer-link {
		color: var(--color-neutral-500);
		padding: 0 0.5rem;
		transition: color 0.2s ease, text-decoration-color 0.2s ease;
		text-decoration: underline;
		text-decoration-color: transparent;
		text-underline-offset: 3px;
		text-decoration-thickness: 1.5px;
	}

	.footer-link:hover {
		color: var(--color-ocean-600);
		text-decoration-color: var(--color-ocean-600);
	}

	:global(.dark) .footer-link {
		color: var(--color-neutral-400);
	}

	:global(.dark) .footer-link:hover {
		color: var(--color-ocean-300);
		text-decoration-color: var(--color-ocean-300);
	}

	/* Tilde wave separator - animated bob */
	.tilde-sep {
		color: var(--color-ocean-500);
		opacity: 0.5;
		font-size: 0.875rem;
		line-height: 1;
		user-select: none;
		display: inline-block;
		animation: tilde-bob 3s ease-in-out infinite;
	}

	/* Reduced motion */
	@media (prefers-reduced-motion: reduce) {
		.wave-back,
		.wave-mid,
		.wave-front {
			animation: none !important;
		}

		.tilde-sep {
			animation: none !important;
		}

		.wave-tint,
		.wave-spotlight,
		.bubble-container {
			display: none !important;
		}
	}
</style>
