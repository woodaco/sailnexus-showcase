<script lang="ts">
	import type { Component } from 'svelte';
	import { slide } from 'svelte/transition';
	import { Zap } from '@lucide/svelte';

	export interface MobileNavItem {
		href: string;
		label: string;
		icon: Component;
		requiresAI?: boolean;
	}

	export interface MobileNavSection {
		title: string;
		items: MobileNavItem[];
	}

	interface Props {
		sections: MobileNavSection[];
		canUseAI: boolean;
		favCount: number;
		nearFavLimit: boolean;
		isActiveRoute: (href: string) => boolean;
		onNavigate: () => void;
	}

	let { sections, canUseAI, favCount, nearFavLimit, isActiveRoute, onNavigate }: Props = $props();
</script>

<div transition:slide={{ duration: 300 }} class="lg:hidden border-t border-border dark:border-cyan-500/20 py-4">
	<div class="grid grid-cols-2 gap-2">
		{#each sections as section}
			{#each section.items as item}
				{@const IconComponent = item.icon}
				{@const isLocked = !!item.requiresAI && !canUseAI}
				<a
					href={item.href}
					class="flex flex-col items-center p-4 rounded-lg transition-colors {isActiveRoute(item.href) ? 'bg-ocean-50 dark:bg-ocean-950/50 text-ocean-600 dark:text-ocean-400' : 'text-gray-600 dark:text-neutral-300 hover:bg-gray-100 dark:hover:bg-neutral-800/50'}"
					onclick={onNavigate}
				>
					<IconComponent class="w-6 h-6 mb-2" />
					<span class="text-sm font-medium">{item.label}</span>
					{#if isLocked}
						<span class="mt-1 inline-flex items-center gap-0.5 px-1.5 py-0.5 rounded-full text-[10px] font-medium bg-purple-900/40 text-purple-400">
							<Zap class="h-2.5 w-2.5" />
							Pro
						</span>
					{/if}
					{#if item.href === '/app/favorites' && favCount > 0}
						<span
							data-testid="favorites-count"
							class="mt-1 inline-flex items-center justify-center px-1.5 py-0.5 text-[10px] font-semibold leading-none rounded-full min-w-[1rem] {nearFavLimit ? 'bg-amber-500 text-white' : 'bg-coral-500 text-white'}"
						>
							{favCount}
						</span>
					{/if}
				</a>
			{/each}
		{/each}
	</div>
</div>
