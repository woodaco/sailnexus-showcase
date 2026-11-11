<script lang="ts">
	import type { Snippet } from 'svelte';
	import * as Tooltip from '$lib/components/ui/tooltip/index.js';
	import type { ScoreBasis } from '$lib/types/boat';
	import { Info } from '@lucide/svelte';

	type Props = {
		basis?: ScoreBasis | null;
		label: string;
		children?: Snippet;
	};

	const { basis, label, children }: Props = $props();

	const asOfDisplay = $derived(
		basis?.asOfUtc ? new Date(basis.asOfUtc).toLocaleDateString() : null
	);
	const isInsufficient = $derived(basis?.status === 'InsufficientData');
</script>

<!--
	Renders a small info-icon tooltip next to a score, surfacing the
	`ScoreBasis` attribution (sample size, segment key, as-of timestamp,
	contributing inputs). When the score is `InsufficientData`, the tooltip
	explains why so the consumer doesn't mistake an "—" placeholder for an
	actual zero.
-->
<Tooltip.Provider delayDuration={150}>
	<Tooltip.Root>
		<Tooltip.Trigger
			class="inline-flex items-center text-neutral-400 hover:text-neutral-600 dark:hover:text-neutral-200 transition-colors align-middle ml-1"
			aria-label="{label} score basis"
		>
			{#if children}
				{@render children()}
			{:else}
				<Info class="w-3.5 h-3.5" />
			{/if}
		</Tooltip.Trigger>
		<Tooltip.Content
			class="max-w-xs rounded-md border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 text-neutral-700 dark:text-neutral-200 shadow-lg p-3 text-xs space-y-1.5 z-50"
			side="top"
			sideOffset={6}
		>
			<div class="font-semibold text-neutral-900 dark:text-white">{label} score basis</div>
			{#if isInsufficient}
				<div class="text-amber-600 dark:text-amber-400">
					Insufficient data
					{#if basis?.statusReason}
						<span class="text-neutral-500 dark:text-neutral-400">({basis.statusReason})</span>
					{/if}
				</div>
			{:else if basis}
				{#if basis.sampleSize > 0}
					<div>Based on <span class="font-medium">{basis.sampleSize}</span> comparable listings</div>
				{/if}
				{#if asOfDisplay}
					<div class="text-neutral-500 dark:text-neutral-400">As of {asOfDisplay}</div>
				{/if}
				{#if basis.availableInputs && basis.availableInputs.length > 0}
					<div>
						<span class="text-neutral-500 dark:text-neutral-400">Inputs:</span>
						{basis.availableInputs.join(', ')}
					</div>
				{/if}
				{#if basis.segmentKey}
					<div class="text-neutral-500 dark:text-neutral-400 font-mono text-[10px] truncate">
						segment {basis.segmentKey}
					</div>
				{/if}
			{:else}
				<div class="text-neutral-500 dark:text-neutral-400">No basis attribution available.</div>
			{/if}
		</Tooltip.Content>
	</Tooltip.Root>
</Tooltip.Provider>
