<script lang="ts">
	/**
	 * The canonical admin tab strip — used both as the top-level tab bar inside
	 * `AdminPage` and as standalone secondary tab strips (e.g., for sub-tabs
	 * inside a tabbed page). Same chrome, same keyboard nav, same overflow
	 * handling, same mobile select fallback no matter where it lives.
	 */
	import { goto } from '$app/navigation';
	import { page } from '$app/stores';
	import { ChevronLeft, ChevronRight } from '@lucide/svelte';
	import type { Component } from 'svelte';
	import { onMount, tick } from 'svelte';

	export interface AdminPageTab {
		id: string;
		label: string;
		href: string;
		icon?: Component;
		badge?: number;
		exact?: boolean;
	}

	interface Props {
		tabs: AdminPageTab[];
		/** Active tab id; if omitted, derived from `$page.url.pathname`. */
		activeTab?: string;
		/** Visible accessible label for the tab list (helps screen readers
		 * disambiguate when multiple tab strips exist on the same page). */
		ariaLabel?: string;
		/** Render a tighter, secondary-feeling strip — slightly smaller
		 * typography and lighter active border. Use for nested sub-tabs. */
		size?: 'default' | 'sub';
	}

	let { tabs, activeTab, ariaLabel = 'Page sections', size = 'default' }: Props = $props();

	const computedActiveTab = $derived.by(() => {
		if (activeTab) return activeTab;
		const path = $page.url.pathname;
		const exactHit = tabs.find((t) => t.exact && path === t.href);
		if (exactHit) return exactHit.id;
		const candidates = tabs.filter(
			(t) => !t.exact && (path === t.href || path.startsWith(t.href + '/'))
		);
		if (candidates.length === 0) return undefined;
		candidates.sort((a, b) => b.href.length - a.href.length);
		return candidates[0].id;
	});

	function onTabSelect(event: Event) {
		const target = event.target as HTMLSelectElement;
		const t = tabs.find((x) => x.id === target.value);
		if (t) goto(t.href);
	}

	let tabStripEl = $state<HTMLDivElement | null>(null);
	let canScrollLeft = $state(false);
	let canScrollRight = $state(false);

	function updateScrollState() {
		const el = tabStripEl;
		if (!el) {
			canScrollLeft = false;
			canScrollRight = false;
			return;
		}
		canScrollLeft = el.scrollLeft > 2;
		canScrollRight = el.scrollLeft + el.clientWidth < el.scrollWidth - 2;
	}

	function scrollTabs(direction: 1 | -1) {
		const el = tabStripEl;
		if (!el) return;
		el.scrollBy({ left: direction * Math.max(120, el.clientWidth * 0.6), behavior: 'smooth' });
	}

	$effect(() => {
		void tabs.length;
		void tick().then(updateScrollState);
	});

	onMount(() => {
		updateScrollState();
		const ro = typeof ResizeObserver !== 'undefined' ? new ResizeObserver(updateScrollState) : null;
		if (tabStripEl && ro) ro.observe(tabStripEl);
		window.addEventListener('resize', updateScrollState);
		return () => {
			ro?.disconnect();
			window.removeEventListener('resize', updateScrollState);
		};
	});

	$effect(() => {
		const id = computedActiveTab;
		if (!id || !tabStripEl) return;
		void tick().then(() => {
			const el = tabStripEl?.querySelector(`a[data-tab-id="${CSS.escape(id)}"]`) as HTMLElement | null;
			el?.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'center' });
		});
	});

	function onTabKeydown(e: KeyboardEvent) {
		if (tabs.length === 0) return;
		const key = e.key;
		if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(key)) return;
		const anchors = Array.from(
			tabStripEl?.querySelectorAll<HTMLAnchorElement>('a[role="tab"]') ?? []
		);
		if (anchors.length === 0) return;
		const current = document.activeElement;
		const idx = anchors.findIndex((a) => a === current);
		let next = idx;
		if (key === 'ArrowLeft') next = idx <= 0 ? anchors.length - 1 : idx - 1;
		else if (key === 'ArrowRight') next = idx === -1 || idx === anchors.length - 1 ? 0 : idx + 1;
		else if (key === 'Home') next = 0;
		else if (key === 'End') next = anchors.length - 1;
		anchors[next]?.focus();
		e.preventDefault();
	}

	const isSub = $derived(size === 'sub');
</script>

<!-- Desktop tab strip with overflow chrome -->
<div class="admin-tab-strip-wrapper hidden border-b sm:block {isSub ? 'border-cyan-400/10' : 'border-cyan-400/15'}">
	{#if canScrollLeft}
		<button
			type="button"
			class="admin-tab-strip-arrow admin-tab-strip-arrow--left"
			aria-label="Scroll tabs left"
			onclick={() => scrollTabs(-1)}
		>
			<ChevronLeft class="h-4 w-4" />
		</button>
	{/if}
	<div
		bind:this={tabStripEl}
		class="admin-tab-strip"
		class:admin-tab-strip--mask-left={canScrollLeft}
		class:admin-tab-strip--mask-right={canScrollRight}
		onscroll={updateScrollState}
	>
		<div
			class="-mb-px flex w-max gap-1 focus:outline-none"
			role="tablist"
			aria-label={ariaLabel}
			tabindex="-1"
			onkeydown={onTabKeydown}
		>
			{#each tabs as tab (tab.id)}
				{@const isActive = tab.id === computedActiveTab}
				{@const Icon = tab.icon}
				<a
					href={tab.href}
					role="tab"
					aria-selected={isActive}
					aria-current={isActive ? 'page' : undefined}
					tabindex={isActive ? 0 : -1}
					data-tab-id={tab.id}
					class="inline-flex shrink-0 items-center gap-2 whitespace-nowrap border-b-2 transition-colors
					{isSub ? 'px-2.5 py-1.5 text-xs font-medium' : 'px-3 py-2 text-sm font-medium'}
					{isActive
						? isSub
							? 'border-cyan-400/70 text-cyan-100'
							: 'border-cyan-400 text-cyan-100'
						: 'border-transparent text-cyan-300/70 hover:border-cyan-400/40 hover:text-cyan-100'}"
				>
					{#if Icon}
						<Icon class="h-4 w-4 {isActive ? 'text-cyan-100' : 'text-cyan-300/60'}" aria-hidden="true" />
					{/if}
					<span>{tab.label}</span>
					{#if tab.badge !== undefined && tab.badge > 0}
						<span
							class="inline-flex min-w-[1.25rem] items-center justify-center rounded-full bg-coral-500 px-1.5 text-[10px] font-bold text-white"
						>
							{tab.badge > 99 ? '99+' : tab.badge}
						</span>
					{/if}
				</a>
			{/each}
		</div>
	</div>
	{#if canScrollRight}
		<button
			type="button"
			class="admin-tab-strip-arrow admin-tab-strip-arrow--right"
			aria-label="Scroll tabs right"
			onclick={() => scrollTabs(1)}
		>
			<ChevronRight class="h-4 w-4" />
		</button>
	{/if}
</div>

<!-- Mobile select fallback -->
<div class="sm:hidden">
	<label class="sr-only" for="admin-tab-strip-select-{ariaLabel.replace(/\s+/g, '-').toLowerCase()}">
		{ariaLabel}
	</label>
	<select
		id="admin-tab-strip-select-{ariaLabel.replace(/\s+/g, '-').toLowerCase()}"
		class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none focus:ring-1 focus:ring-cyan-400/60"
		value={computedActiveTab}
		onchange={onTabSelect}
	>
		{#each tabs as tab (tab.id)}
			<option value={tab.id}>{tab.label}</option>
		{/each}
	</select>
</div>

<style>
	.admin-tab-strip-wrapper {
		position: relative;
	}

	.admin-tab-strip {
		overflow-x: auto;
		scrollbar-width: none;
	}
	.admin-tab-strip::-webkit-scrollbar {
		display: none;
	}

	.admin-tab-strip--mask-left {
		mask-image: linear-gradient(to right, transparent 0, black 2rem, black calc(100% - 2rem), black 100%);
		-webkit-mask-image: linear-gradient(to right, transparent 0, black 2rem, black calc(100% - 2rem), black 100%);
	}
	.admin-tab-strip--mask-right {
		mask-image: linear-gradient(to right, black 0, black 2rem, black calc(100% - 2rem), transparent 100%);
		-webkit-mask-image: linear-gradient(to right, black 0, black 2rem, black calc(100% - 2rem), transparent 100%);
	}
	.admin-tab-strip--mask-left.admin-tab-strip--mask-right {
		mask-image: linear-gradient(to right, transparent 0, black 2rem, black calc(100% - 2rem), transparent 100%);
		-webkit-mask-image: linear-gradient(to right, transparent 0, black 2rem, black calc(100% - 2rem), transparent 100%);
	}

	.admin-tab-strip-arrow {
		position: absolute;
		top: 0;
		bottom: 0.125rem;
		display: inline-flex;
		align-items: center;
		justify-content: center;
		width: 1.75rem;
		background: rgb(2 6 23 / 0.7);
		color: rgb(165 243 252);
		z-index: 1;
		border: 0;
		cursor: pointer;
		transition: background 120ms;
	}
	.admin-tab-strip-arrow:hover {
		background: rgb(2 6 23 / 0.9);
		color: rgb(207 250 254);
	}
	.admin-tab-strip-arrow--left {
		left: 0;
	}
	.admin-tab-strip-arrow--right {
		right: 0;
	}
</style>
