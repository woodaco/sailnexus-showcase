<script lang="ts">
	import { fade } from 'svelte/transition';
	import { AlertCircle, X } from '@lucide/svelte';
	import * as Button from '$lib/components/ui/button';
	import type { BulkModerationResultDto } from '$lib/services/apiService';

	interface Props {
		failures: BulkModerationResultDto['failures'];
		action: 'approved' | 'rejected' | null;
		onDismiss: () => void;
	}

	let { failures, action, onDismiss }: Props = $props();
</script>

{#if failures.length > 0}
	<div
		class="cyber-card p-4 border border-amber-400/40 bg-amber-500/10"
		transition:fade={{ duration: 150 }}
	>
		<div class="flex items-start justify-between gap-3">
			<div class="flex items-start gap-2 flex-1">
				<AlertCircle class="w-5 h-5 text-amber-300 shrink-0 mt-0.5" />
				<div class="flex-1">
					<p class="text-sm font-semibold text-amber-200">
						{failures.length}
						item{failures.length === 1 ? '' : 's'} failed to be
						{action ?? 'processed'}
					</p>
					<ul class="mt-2 space-y-1 max-h-40 overflow-y-auto pr-2">
						{#each failures as failure (failure.entityId + ':' + failure.isListing)}
							<li class="text-xs text-amber-100/90 font-mono">
								<span class="text-amber-300">[{failure.code}]</span>
								{failure.isListing ? 'listing' : 'boat'} #{failure.entityId}:
								<span class="text-amber-100/70">{failure.message}</span>
							</li>
						{/each}
					</ul>
				</div>
			</div>
			<Button.Root
				size="sm"
				variant="ghost"
				class="text-amber-200 hover:bg-amber-500/20 shrink-0"
				onclick={onDismiss}
			>
				<X class="w-4 h-4" />
			</Button.Root>
		</div>
	</div>
{/if}
