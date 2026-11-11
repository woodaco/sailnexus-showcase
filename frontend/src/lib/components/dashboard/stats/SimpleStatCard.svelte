<script lang="ts">
	import { fly } from 'svelte/transition';
	import { goto } from '$app/navigation';
	import type { Component } from 'svelte';

	type Theme = 'aqua' | 'emerald' | 'violet';

	interface Props {
		theme: Theme;
		label: string;
		count: number;
		hint: string;
		icon: Component;
		href: string;
		delay?: number;
		testid?: string;
		countTestid?: string;
	}
	let {
		theme,
		label,
		count,
		hint,
		icon: Icon,
		href,
		delay = 0,
		testid,
		countTestid
	}: Props = $props();

	const cardClass = $derived(`stat-card stat-card-${themeKey(theme)}`);
	const sweepClass = $derived(`stat-card-sweep stat-card-sweep-${theme}`);
	const labelClass = $derived(`stat-card-label stat-card-label-${theme}`);
	const iconClass = $derived(`stat-card-icon stat-card-icon-${theme}`);
	const numberClass = $derived(`stat-card-number stat-card-number-${theme}`);

	function themeKey(t: Theme): string {
		switch (t) {
			case 'aqua': return 'searches';
			case 'emerald': return 'alerts';
			case 'violet': return 'totalsearches';
		}
	}
</script>

<div
	class={cardClass}
	in:fly={{ y: 20, duration: 400, delay }}
	onclick={() => goto(href)}
	role="link"
	tabindex="0"
	onkeydown={(e) => e.key === 'Enter' && goto(href)}
	data-testid={testid}
>
	<div class={sweepClass}></div>
	<div class="stat-card-top">
		<div class="flex items-center justify-between gap-3">
			<p class={labelClass}>{label}</p>
			<div class={iconClass}>
				<Icon class="w-7 h-7 text-white" />
			</div>
		</div>
		<p class={numberClass} data-testid={countTestid}>{count}</p>
	</div>
	<div class="stat-card-footer stat-card-footer-muted">
		<span class="stat-card-footer-hint">{hint}</span>
	</div>
</div>
