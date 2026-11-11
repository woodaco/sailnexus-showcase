<script lang="ts">
	import { Inbox } from '@lucide/svelte';
	import type { Component, Snippet } from 'svelte';

	interface Props {
		title?: string;
		description?: string;
		icon?: Component;
		/** Optional call-to-action area (buttons / links) */
		action?: Snippet;
		compact?: boolean;
	}

	let {
		title = 'Nothing to show yet',
		description,
		icon,
		action,
		compact = false
	}: Props = $props();

	const Icon = $derived(icon ?? (Inbox as unknown as Component));
</script>

<div
	class="flex flex-col items-center justify-center text-center text-cyan-300/70 {compact
		? 'gap-2 py-6'
		: 'gap-3 py-12'}"
	role="status"
>
	<div
		class="flex items-center justify-center rounded-full bg-cyan-400/10 {compact
			? 'h-10 w-10'
			: 'h-14 w-14'}"
	>
		<Icon class="text-cyan-300 {compact ? 'h-5 w-5' : 'h-7 w-7'}" />
	</div>
	<div>
		<p class="font-medium text-cyan-100 {compact ? 'text-sm' : 'text-base'}">{title}</p>
		{#if description}
			<p class="mt-1 max-w-md text-sm text-cyan-300/60">{description}</p>
		{/if}
	</div>
	{#if action}
		<div class="mt-1">{@render action()}</div>
	{/if}
</div>
