<script lang="ts">
	import type { HTMLAttributes } from "svelte/elements";
	import { cn, type WithElementRef } from "$lib/utils.js";
	import { onMount } from 'svelte';
	import { gsap } from 'gsap';

	let {
		ref = $bindable(null),
		class: className,
		children,
		...restProps
	}: WithElementRef<HTMLAttributes<HTMLDivElement>> = $props();

	// 🎮 Epic gaming enhancements
	onMount(() => {
		if (ref && className?.includes('gaming-card')) {
			gsap.fromTo(ref,
				{ y: 20, opacity: 0, scale: 0.95 },
				{ y: 0, opacity: 1, scale: 1, duration: 0.6, ease: 'power2.out' }
			);
		}
	});
</script>

<div
	bind:this={ref}
	data-slot="card"
	class={cn(
		"bg-card text-card-foreground flex flex-col gap-6 rounded-xl border border-border py-6 shadow-depth-1 gaming-card-base",
		className
	)}
	{...restProps}
>
	{@render children?.()}
</div>

<style>
	:global(.gaming-card-base) {
		position: relative;
		backdrop-filter: blur(8px);
		transition: all 0.3s ease;
	}

	:global(.gaming-card-base::before) {
		content: '';
		position: absolute;
		inset: 0;
		background: linear-gradient(45deg, transparent, rgba(255, 255, 255, 0.05), transparent);
		opacity: 0;
		transition: opacity 0.3s ease;
		pointer-events: none;
		border-radius: inherit;
	}

	:global(.gaming-card-base:hover::before) {
		opacity: 1;
	}

	:global(.gaming-card-base:hover) {
		transform: scale(1.02);
	}

	/* Gaming variants */
	:global(.gaming-ocean) {
		border-color: rgba(0, 105, 148, 0.3);
		background: linear-gradient(135deg, rgba(0, 105, 148, 0.1), rgba(0, 136, 255, 0.1));
		animation: ocean-glow 3s ease-in-out infinite alternate;
	}

	:global(.gaming-cyber) {
		border-color: rgba(6, 182, 212, 0.3);
		background: linear-gradient(135deg, rgba(6, 182, 212, 0.1), rgba(59, 130, 246, 0.1));
		animation: cyber-glow 3s ease-in-out infinite alternate;
	}

	:global(.gaming-matrix) {
		border-color: rgba(34, 197, 94, 0.3);
		background: linear-gradient(135deg, rgba(34, 197, 94, 0.1), rgba(16, 185, 129, 0.1));
		animation: matrix-glow 3s ease-in-out infinite alternate;
	}

	:global(.gaming-space) {
		border-color: rgba(147, 51, 234, 0.3);
		background: linear-gradient(135deg, rgba(147, 51, 234, 0.1), rgba(236, 72, 153, 0.1));
		animation: space-glow 3s ease-in-out infinite alternate;
	}

	@keyframes ocean-glow {
		from { box-shadow: 0 0 15px rgba(0, 105, 148, 0.2); }
		to { box-shadow: 0 0 25px rgba(0, 105, 148, 0.3), 0 0 35px rgba(0, 136, 255, 0.1); }
	}

	@keyframes cyber-glow {
		from { box-shadow: 0 0 15px rgba(6, 182, 212, 0.2); }
		to { box-shadow: 0 0 25px rgba(6, 182, 212, 0.3), 0 0 35px rgba(59, 130, 246, 0.1); }
	}

	@keyframes matrix-glow {
		from { box-shadow: 0 0 15px rgba(34, 197, 94, 0.2); }
		to { box-shadow: 0 0 25px rgba(34, 197, 94, 0.3), 0 0 35px rgba(16, 185, 129, 0.1); }
	}

	@keyframes space-glow {
		from { box-shadow: 0 0 15px rgba(147, 51, 234, 0.2); }
		to { box-shadow: 0 0 25px rgba(147, 51, 234, 0.3), 0 0 35px rgba(236, 72, 153, 0.1); }
	}
</style>
