<script lang="ts">
	import { ChevronDown } from '@lucide/svelte';
	import { slide } from 'svelte/transition';
	import type { Snippet } from 'svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('CollapsibleWidget');

	let {
		widgetId,
		testId,
		headerContent,
		children,
		accentGradient = 'from-ocean-400 via-aqua-400 to-ocean-400',
		minHeight = 'min-h-[400px]'
	}: {
		widgetId: string;
		testId: string;
		headerContent: Snippet;
		children: Snippet;
		accentGradient?: string;
		minHeight?: string;
	} = $props();

	const STORAGE_KEY = 'sailnexus-widget-collapsed';

	function getInitialState(): boolean {
		try {
			const stored = localStorage.getItem(STORAGE_KEY);
			if (stored) {
				const parsed = JSON.parse(stored);
				return parsed[widgetId] === true;
			}
		} catch (err) {
			log.debug('localStorage read failed', { widgetId, error: String(err) });
		}
		return false;
	}

	function persistState(collapsed: boolean) {
		try {
			const stored = localStorage.getItem(STORAGE_KEY);
			const parsed = stored ? JSON.parse(stored) : {};
			parsed[widgetId] = collapsed;
			localStorage.setItem(STORAGE_KEY, JSON.stringify(parsed));
		} catch (err) {
			log.debug('localStorage write failed', { widgetId, error: String(err) });
		}
	}

	let isCollapsed = $state(getInitialState());

	function toggle() {
		isCollapsed = !isCollapsed;
		persistState(isCollapsed);
	}
</script>

<div
	class="group relative bg-card dark:bg-neutral-900/50
		rounded-2xl border border-border dark:border-neutral-700/50
		shadow-depth-2 hover:shadow-depth-3 transition-all duration-500 overflow-hidden {isCollapsed ? '' : minHeight}"
	data-testid={testId}
>
	<!-- Top accent gradient bar -->
	<div class="absolute top-0 left-0 right-0 h-1
		bg-gradient-to-r {accentGradient}"></div>

	<!-- Header -->
	<div class="flex items-center justify-between px-6 py-5 border-b border-border/50 dark:border-neutral-800
		hover:bg-neutral-50/50 dark:hover:bg-neutral-800/30 transition-colors duration-200">
		<div class="flex-1 min-w-0">
			{@render headerContent()}
		</div>
		<button type="button"
			onclick={toggle}
			class="ml-3 p-2 rounded-lg text-neutral-400 hover:text-neutral-600
				dark:hover:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800
				active:scale-[0.97] transition-all duration-200 flex-shrink-0 cursor-pointer"
			aria-label={isCollapsed ? 'Expand widget' : 'Collapse widget'}
			data-testid="collapse-btn"
		>
			<ChevronDown class="w-5 h-5 transition-transform duration-300 ease-out {isCollapsed ? '-rotate-90' : ''}" />
		</button>
	</div>

	<!-- Collapsible Content -->
	{#if !isCollapsed}
		<div transition:slide={{ duration: 300 }} data-testid="widget-content">
			{@render children()}
		</div>
	{/if}
</div>
