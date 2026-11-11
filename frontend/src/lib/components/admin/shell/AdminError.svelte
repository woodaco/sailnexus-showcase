<script lang="ts">
	import { AlertTriangle, RefreshCw } from '@lucide/svelte';
	import type { Snippet } from 'svelte';

	interface Props {
		title?: string;
		message?: string;
		/** Show a retry button that calls this handler */
		onRetry?: () => void;
		retryLabel?: string;
		compact?: boolean;
		/** Optional extra content (e.g. correlation id, stack details) */
		details?: Snippet;
	}

	let {
		title = 'Something went wrong',
		message,
		onRetry,
		retryLabel = 'Try again',
		compact = false,
		details
	}: Props = $props();
</script>

<div
	role="alert"
	class="flex flex-col items-start gap-2 rounded-lg border border-rose-500/30 bg-rose-500/10 text-rose-100 {compact
		? 'p-3'
		: 'p-4 sm:p-5'}"
>
	<div class="flex items-start gap-2">
		<AlertTriangle class="mt-0.5 h-5 w-5 flex-shrink-0 text-rose-300" aria-hidden="true" />
		<div class="min-w-0 flex-1">
			<p class="font-medium {compact ? 'text-sm' : 'text-base'}">{title}</p>
			{#if message}
				<p class="mt-0.5 text-sm text-rose-200/80">{message}</p>
			{/if}
		</div>
	</div>
	{#if details}
		<div class="w-full text-xs text-rose-200/70">{@render details()}</div>
	{/if}
	{#if onRetry}
		<button
			type="button"
			class="mt-1 inline-flex items-center gap-1.5 rounded-md border border-rose-300/40 bg-rose-500/20 px-3 py-1.5 text-sm font-medium text-rose-50 hover:bg-rose-500/30"
			onclick={onRetry}
		>
			<RefreshCw class="h-4 w-4" />
			{retryLabel}
		</button>
	{/if}
</div>
