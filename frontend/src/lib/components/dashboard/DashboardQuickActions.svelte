<script lang="ts">
	import { TrendingUp, Heart, Search, Bell } from '@lucide/svelte';
	import { scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';

	type TabId = 'overview' | 'favorites' | 'searches' | 'alerts';

	let {
		activeTab,
		onTabChange
	}: {
		activeTab: TabId;
		onTabChange: (tab: TabId) => void;
	} = $props();

	const tabs = [
		{ id: 'overview' as const, label: 'Overview', icon: TrendingUp },
		{ id: 'favorites' as const, label: 'Favorites', icon: Heart },
		{ id: 'searches' as const, label: 'Saved Searches', icon: Search },
		{ id: 'alerts' as const, label: 'Price Alerts', icon: Bell }
	];

	let tabRefs = $state<Record<TabId, HTMLButtonElement | null>>({
		overview: null,
		favorites: null,
		searches: null,
		alerts: null
	});

	function focusTab(id: TabId) {
		onTabChange(id);
		// Roving tabindex: move keyboard focus to the new tab.
		queueMicrotask(() => tabRefs[id]?.focus());
	}

	function handleKeydown(e: KeyboardEvent) {
		const idx = tabs.findIndex((t) => t.id === activeTab);
		if (idx < 0) return;
		switch (e.key) {
			case 'ArrowRight': {
				e.preventDefault();
				const next = tabs[(idx + 1) % tabs.length];
				focusTab(next.id);
				break;
			}
			case 'ArrowLeft': {
				e.preventDefault();
				const prev = tabs[(idx - 1 + tabs.length) % tabs.length];
				focusTab(prev.id);
				break;
			}
			case 'Home': {
				e.preventDefault();
				focusTab(tabs[0].id);
				break;
			}
			case 'End': {
				e.preventDefault();
				focusTab(tabs[tabs.length - 1].id);
				break;
			}
		}
	}
</script>

<div
	role="tablist"
	aria-label="Dashboard sections"
	tabindex="-1"
	onkeydown={handleKeydown}
	class="relative flex flex-wrap justify-center sm:justify-start gap-1 p-1.5 mb-8
	bg-card/80 dark:bg-neutral-800/50 backdrop-blur-sm
	rounded-2xl shadow-depth-1 border border-border/60 dark:border-neutral-700/50">
	{#each tabs as tab}
		{@const IconComponent = tab.icon}
		<button
			bind:this={tabRefs[tab.id]}
			role="tab"
			type="button"
			id="dashboard-tab-{tab.id}"
			data-testid="tab-{tab.id}"
			aria-selected={activeTab === tab.id}
			aria-controls="dashboard-panel-{tab.id}"
			tabindex={activeTab === tab.id ? 0 : -1}
			onclick={() => onTabChange(tab.id)}
			class="relative flex items-center gap-2 px-5 py-2.5 rounded-xl cursor-pointer
				text-sm font-medium transition-all duration-300 ease-out z-10
				hover:scale-[1.02] active:scale-[0.98]
				focus-visible:ring-2 focus-visible:ring-ocean-500 focus-visible:outline-none
				{activeTab === tab.id
					? 'text-white'
					: 'text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 hover:bg-neutral-100/50 dark:hover:bg-neutral-700/50'}"
		>
			{#if activeTab === tab.id}
				<div class="absolute inset-0 bg-gradient-to-r from-ocean-600 via-aqua-500 to-ocean-600
					rounded-xl shadow-ocean-lg -z-10"
					in:scale={{ duration: 300, easing: cubicOut }}></div>
			{/if}
			<IconComponent class="w-4 h-4" />
			<span>{tab.label}</span>
		</button>
	{/each}
</div>
