<script lang="ts">
	import { Sparkles, Check, X } from '@lucide/svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { ClusterLabelSuggestion } from '$lib/services/clusterAdminService';

	const log = logger.scoped('ClusterLabelSuggestModal');

	interface Props {
		open: boolean;
		clusterKey: string;
		onClose: () => void;
		onAccept: (suggestion: ClusterLabelSuggestion) => void;
	}
	let { open, clusterKey, onClose, onAccept }: Props = $props();

	let loading = $state(false);
	let error = $state<string | null>(null);
	let suggestions = $state<ClusterLabelSuggestion[]>([]);

	async function fetchSuggestions() {
		loading = true;
		error = null;
		suggestions = [];
		try {
			const result = await clusterAdminStore.suggestLabel(clusterKey);
			suggestions = result.suggestions;
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'LLM call failed';
			error = msg;
			log.error('suggest-label failed', { err });
		} finally {
			loading = false;
		}
	}

	// Track the last fetched key so we re-fetch when the modal is re-opened
	// against a different cluster (e.g. user closes, navigates, re-opens).
	let lastFetchedKey = $state<string | null>(null);

	$effect(() => {
		if (open) {
			if (clusterKey !== lastFetchedKey) {
				suggestions = [];
				error = null;
				lastFetchedKey = clusterKey;
			}
			if (suggestions.length === 0 && !loading && !error) {
				void fetchSuggestions();
			}
		} else {
			suggestions = [];
			error = null;
			lastFetchedKey = null;
		}
	});

	function accept(suggestion: ClusterLabelSuggestion) {
		onAccept(suggestion);
		onClose();
		toastStore.success('Label suggestion accepted', `"${suggestion.label}"`);
	}
</script>

{#if open}
	<div
		class="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 backdrop-blur-sm"
		role="dialog"
		aria-modal="true"
		aria-labelledby="suggest-label-modal-title"
		data-testid="cluster-suggest-label-modal"
	>
		<div class="w-full max-w-lg rounded-lg border border-cyan-400/30 bg-slate-900 p-4 shadow-xl">
			<header class="mb-3 flex items-center justify-between">
				<h2 id="suggest-label-modal-title" class="flex items-center gap-2 text-base font-semibold text-cyan-50">
					<Sparkles class="h-4 w-4 text-amber-300" />
					LLM label suggestions
				</h2>
				<button
					type="button"
					class="rounded p-1 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100"
					onclick={onClose}
					aria-label="Close"
				>
					<X class="h-4 w-4" />
				</button>
			</header>

			{#if loading}
				<p class="text-sm text-cyan-300/70">Asking the local LLM for ideas…</p>
			{:else if error}
				<div class="rounded border border-red-400/30 bg-red-500/10 p-3 text-sm text-red-200">
					<p class="font-medium">Couldn't fetch suggestions</p>
					<p class="mt-1 text-xs">{error}</p>
					<button
						type="button"
						class="mt-2 rounded border border-red-400/40 px-2 py-1 text-xs text-red-100 hover:bg-red-400/15"
						onclick={fetchSuggestions}
					>
						Retry
					</button>
				</div>
			{:else if suggestions.length === 0}
				<p class="text-sm text-cyan-300/70">No suggestions returned.</p>
			{:else}
				<ul class="flex flex-col gap-2" data-testid="suggestion-list">
					{#each suggestions as suggestion, i (i)}
						<li
							class="rounded border border-cyan-400/20 bg-slate-900/60 p-3"
							data-testid="suggestion-row"
						>
							<div class="flex items-start justify-between gap-2">
								<div class="min-w-0 flex-1">
									<div class="flex items-baseline gap-2">
										<span class="font-semibold text-cyan-50">{suggestion.label}</span>
										<span class="font-mono text-[10px] text-cyan-300/60">
											{(suggestion.confidence * 100).toFixed(0)}% conf
										</span>
									</div>
									<p class="mt-1 text-xs text-cyan-200/90">{suggestion.description}</p>
									{#if suggestion.keyThemes.length > 0}
										<div class="mt-1 flex flex-wrap gap-1">
											{#each suggestion.keyThemes as theme}
												<span class="rounded bg-slate-800/80 px-1.5 py-0.5 text-[10px] text-cyan-300">
													{theme}
												</span>
											{/each}
										</div>
									{/if}
								</div>
								<button
									type="button"
									class="inline-flex shrink-0 items-center gap-1 rounded-md border border-cyan-400/50 bg-cyan-500/20 px-2 py-1 text-xs font-medium text-cyan-50 hover:bg-cyan-500/30"
									onclick={() => accept(suggestion)}
									data-testid="suggestion-accept"
								>
									<Check class="h-3 w-3" />
									Use
								</button>
							</div>
						</li>
					{/each}
				</ul>
			{/if}
		</div>
	</div>
{/if}
