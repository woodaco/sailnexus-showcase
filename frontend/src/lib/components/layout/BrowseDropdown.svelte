<script lang="ts">
	import type { Component } from 'svelte';
	import { slide } from 'svelte/transition';
	import { Sailboat, ChevronDown } from '@lucide/svelte';

	export interface BrowseItem {
		href: string;
		label: string;
		icon: Component;
		description: string;
	}

	interface Props {
		items: BrowseItem[];
		open: boolean;
		isActiveRoute: (href: string) => boolean;
		onToggle: () => void;
		onClose: () => void;
	}

	let { items, open, isActiveRoute, onToggle, onClose }: Props = $props();

	let isBrowseActive = $derived(items.some((item) => isActiveRoute(item.href)));

	function handleKeydown(e: KeyboardEvent) {
		if (e.key === 'Escape') onClose();
	}
</script>

<div class="relative" role="navigation">
	<button
		type="button"
		class="nav-item {isBrowseActive ? 'nav-item-active' : ''}"
		onclick={onToggle}
		onkeydown={handleKeydown}
		aria-expanded={open}
		aria-haspopup="true"
	>
		<Sailboat class="w-4 h-4" />
		<span>Browse</span>
		<ChevronDown class="w-3 h-3 ml-0.5 transition-transform duration-200 {open ? 'rotate-180' : ''}" />
		{#if isBrowseActive}
			<div class="nav-active-bar"></div>
		{/if}
	</button>

	{#if open}
		<!-- Backdrop to close -->
		<div
			class="fixed inset-0 z-10"
			onclick={onClose}
			onkeydown={(e) => { if (e.key === 'Escape') onClose(); }}
			role="button"
			tabindex="-1"
			aria-label="Close browse menu"
		></div>

		<div class="browse-dropdown" transition:slide={{ duration: 200 }}>
			{#each items as item}
				{@const IconComponent = item.icon}
				<a
					href={item.href}
					class="group browse-dropdown-item hover:bg-gradient-to-r hover:from-ocean-50/50 hover:to-aqua-50/50 dark:hover:from-ocean-900/30 dark:hover:to-aqua-900/30 transition-colors duration-200 {isActiveRoute(item.href) ? 'browse-dropdown-item-active' : ''}"
					onclick={onClose}
				>
					<div class="flex items-center gap-3">
						<div class="p-1.5 rounded-lg bg-ocean-500/10 dark:bg-ocean-400/10">
							<IconComponent class="w-4 h-4 text-ocean-600 dark:text-ocean-400 group-hover:scale-110 transition-transform duration-200" />
						</div>
						<div>
							<div class="text-sm font-medium text-gray-700 dark:text-neutral-200">{item.label}</div>
							<div class="text-xs text-gray-500 dark:text-neutral-500">{item.description}</div>
						</div>
					</div>
				</a>
			{/each}
		</div>
	{/if}
</div>

<style>
	/* Nav item base — duplicated from AppNavbar so this component is self-contained.
	   The styles match the parent's contract. */
	.nav-item {
		position: relative;
		display: flex;
		align-items: center;
		gap: 0.375rem;
		padding: 0.5rem 0.875rem;
		border-radius: 0.5rem;
		font-size: 0.875rem;
		font-weight: 500;
		color: var(--color-neutral-600);
		transition: all 0.2s ease;
		cursor: pointer;
		background: transparent;
		border: none;
		text-decoration: none;
		white-space: nowrap;
	}

	:global(.dark) .nav-item {
		color: var(--color-neutral-300);
	}

	.nav-item :global(svg) {
		transition: transform 0.2s ease;
	}

	.nav-item:hover {
		color: var(--color-ocean-600);
		background: radial-gradient(ellipse at bottom center, rgba(59, 130, 246, 0.08) 0%, transparent 70%);
	}

	:global(.dark) .nav-item:hover {
		color: var(--color-ocean-300);
	}

	.nav-item:hover :global(svg) {
		transform: scale(1.1);
	}

	.nav-item-active {
		color: var(--color-ocean-600);
		background: rgba(59, 130, 246, 0.08);
	}

	:global(.dark) .nav-item-active {
		color: var(--color-ocean-400);
	}

	.nav-active-bar {
		position: absolute;
		bottom: 0;
		left: 0;
		width: 100%;
		height: 3px;
		border-radius: 1.5px;
		background: linear-gradient(90deg,
			var(--color-ocean-400),
			var(--color-aqua-400),
			var(--color-ocean-400)
		);
		background-size: 200% 100%;
		animation: wave-shimmer 2s linear infinite;
		box-shadow: 0 4px 12px rgba(56, 189, 248, 0.35);
	}

	.browse-dropdown {
		position: absolute;
		top: calc(100% + 0.5rem);
		left: 0;
		z-index: 20;
		width: 280px;
		background: rgba(255, 255, 255, 0.98);
		backdrop-filter: blur(12px);
		border: 1px solid rgba(209, 213, 219, 0.8);
		border-radius: 0.75rem;
		padding: 0.5rem;
		padding-top: calc(0.5rem + 2px);
		box-shadow: 0 10px 40px rgba(0, 0, 0, 0.1);
		animation: dropdown-enter 0.2s ease-out;
		overflow: hidden;
	}

	:global(.dark) .browse-dropdown {
		background: rgba(15, 23, 42, 0.98);
		border-color: rgba(59, 130, 246, 0.2);
		box-shadow: 0 10px 40px rgba(0, 0, 0, 0.4);
	}

	.browse-dropdown::before {
		content: '';
		position: absolute;
		top: 0;
		left: 0;
		right: 0;
		height: 2px;
		background: linear-gradient(90deg, var(--color-ocean-500), var(--color-aqua-500));
	}

	.browse-dropdown-item {
		display: block;
		padding: 0.625rem 0.75rem;
		border-radius: 0.5rem;
		transition: background 0.15s ease;
		text-decoration: none;
	}

	.browse-dropdown-item:hover {
		background: rgba(59, 130, 246, 0.1);
	}

	.browse-dropdown-item-active {
		background: rgba(59, 130, 246, 0.08);
	}
</style>
