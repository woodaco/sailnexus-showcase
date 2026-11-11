<script lang="ts">
	import { ChevronRight, MoreHorizontal } from '@lucide/svelte';
	import type { Snippet } from 'svelte';
	import AdminTabStrip, { type AdminPageTab } from './AdminTabStrip.svelte';

	export type { AdminPageTab };

	export interface AdminPageCrumb {
		label: string;
		href?: string;
	}

	interface Props {
		title: string;
		description?: string;
		breadcrumbs?: AdminPageCrumb[];
		tabs?: AdminPageTab[];
		/** Active tab id; if omitted, derived from the current URL path. */
		activeTab?: string;
		/** Right-aligned page actions. Collapse into an overflow menu under sm. */
		actions?: Snippet;
		children: Snippet;
	}

	let {
		title,
		description,
		breadcrumbs,
		tabs,
		activeTab,
		actions,
		children
	}: Props = $props();

	let showMobileActions = $state(false);
</script>

<header class="admin-page-header mb-6 flex flex-col gap-3">
	{#if breadcrumbs && breadcrumbs.length > 0}
		<nav aria-label="Breadcrumb" class="-mb-1 text-xs text-cyan-300/60">
			<ol class="flex flex-wrap items-center gap-1">
				{#each breadcrumbs as crumb, i (i)}
					<li class="flex items-center gap-1">
						{#if crumb.href && i < breadcrumbs.length - 1}
							<a href={crumb.href} class="hover:text-cyan-200">{crumb.label}</a>
						{:else}
							<span class="text-cyan-200">{crumb.label}</span>
						{/if}
						{#if i < breadcrumbs.length - 1}
							<ChevronRight class="h-3 w-3 text-cyan-400/40" />
						{/if}
					</li>
				{/each}
			</ol>
		</nav>
	{/if}

	<div class="flex flex-wrap items-start justify-between gap-3">
		<div class="min-w-0 flex-1">
			<h1
				class="text-2xl font-semibold tracking-tight text-cyan-50 sm:text-3xl"
				data-testid="admin-page-title"
			>
				{title}
			</h1>
			{#if description}
				<p class="mt-1 text-sm text-cyan-300/70">{description}</p>
			{/if}
		</div>

		{#if actions}
			<!-- Desktop / tablet: render actions inline -->
			<div class="hidden flex-wrap items-center gap-2 sm:flex">
				{@render actions()}
			</div>

			<!-- Mobile: collapse to a menu button -->
			<div class="relative sm:hidden">
				<button
					type="button"
					class="inline-flex h-9 w-9 items-center justify-center rounded-md border border-cyan-400/20 bg-cyan-400/5 text-cyan-200 hover:bg-cyan-400/15"
					aria-label="Page actions"
					aria-expanded={showMobileActions}
					onclick={() => (showMobileActions = !showMobileActions)}
				>
					<MoreHorizontal class="h-5 w-5" />
				</button>
				{#if showMobileActions}
					<button
						type="button"
						aria-label="Close actions"
						class="fixed inset-0 z-40"
						onclick={() => (showMobileActions = false)}
					></button>
					<div
						class="absolute right-0 top-full z-50 mt-1 flex w-56 flex-col gap-1 rounded-lg border border-cyan-400/20 bg-slate-900/95 p-2 shadow-xl backdrop-blur"
						role="menu"
					>
						{@render actions()}
					</div>
				{/if}
			</div>
		{/if}
	</div>

	{#if tabs && tabs.length > 0}
		<AdminTabStrip {tabs} {activeTab} ariaLabel="Page sections" />
	{/if}
</header>

<div class="admin-page-body">
	{@render children()}
</div>
