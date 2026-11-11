<script lang="ts">
	import { onMount } from 'svelte';
	import { Tag } from '@lucide/svelte';
	import { AdminBadge } from '$lib/components/admin/shell';
	import {
		getSimilarBoats,
		type SegmentListingDto
	} from '$lib/services/discovery/clusterDiscoveryService';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('SimilarBoatsPanel');

	interface Props {
		boatListingId: number;
		limit?: number;
		/** Hide the panel entirely if the boat isn't in a cluster — used on
		 * the boat detail page so we don't render an empty section. */
		hideOnEmpty?: boolean;
	}

	const { boatListingId, limit = 6, hideOnEmpty = true }: Props = $props();

	let boats = $state<SegmentListingDto[] | null>(null);
	let loading = $state(true);
	let error = $state<string | null>(null);

	onMount(async () => {
		try {
			boats = await getSimilarBoats(boatListingId, limit);
		} catch (err) {
			// 404 just means the boat isn't in a cluster yet (not an error
			// the user needs to see). Log + render the empty state.
			const message = err instanceof Error ? err.message : String(err);
			if (!/404|not\s+found/i.test(message)) {
				error = message;
				log.warn('similar boats fetch failed', { err });
			}
			boats = [];
		} finally {
			loading = false;
		}
	});

	function fmtPrice(n: number | null): string {
		if (n === null) return '—';
		return `$${Math.round(n).toLocaleString()}`;
	}

	function fmtLength(n: number | null): string {
		if (n === null) return '';
		return `${n.toFixed(0)} ft`;
	}
</script>

{#if loading}
	<section class="rounded-lg border border-cyan-400/10 bg-slate-900/30 p-4">
		<h3 class="text-sm font-semibold text-cyan-100">Similar boats</h3>
		<p class="mt-2 text-xs text-cyan-300/60">Loading similar boats…</p>
	</section>
{:else if error}
	<section class="rounded-lg border border-red-400/15 bg-slate-900/30 p-4">
		<h3 class="text-sm font-semibold text-red-100">Couldn't load similar boats</h3>
		<p class="mt-2 text-xs text-red-300/80">{error}</p>
	</section>
{:else if !boats || boats.length === 0}
	{#if !hideOnEmpty}
		<section class="rounded-lg border border-cyan-400/10 bg-slate-900/30 p-4">
			<h3 class="text-sm font-semibold text-cyan-100">Similar boats</h3>
			<p class="mt-2 text-xs text-cyan-300/60">
				This boat hasn't been placed in a market segment yet — the clustering
				engine groups boats by spec + market characteristics; new arrivals
				typically join a segment within 24 hours.
			</p>
		</section>
	{/if}
{:else}
	<section
		class="rounded-lg border border-cyan-400/10 bg-slate-900/30 p-4"
		data-testid="similar-boats-panel"
	>
		<header class="mb-3 flex items-center justify-between">
			<h3 class="text-sm font-semibold text-cyan-100">Similar boats</h3>
			<span class="text-[11px] text-cyan-300/60">
				From the same market segment, ranked by similarity
			</span>
		</header>

		<ul class="grid gap-2 md:grid-cols-2 lg:grid-cols-3">
			{#each boats as boat (boat.id)}
				<li
					class="rounded-md border border-cyan-400/10 bg-slate-900/40 p-3 transition hover:border-cyan-400/30"
					data-testid="similar-boat-card"
				>
					{#if boat.url}
						<a
							href={boat.url}
							target="_blank"
							rel="noopener noreferrer"
							class="text-sm font-medium text-cyan-100 hover:underline"
						>
							{boat.title}
						</a>
					{:else}
						<span class="text-sm font-medium text-cyan-100">{boat.title}</span>
					{/if}

					<div class="mt-2 flex items-center justify-between gap-2 text-xs">
						<div class="flex flex-wrap items-center gap-1.5 text-cyan-300/80">
							{#if boat.year !== null}<span class="font-mono">{boat.year}</span>{/if}
							{#if boat.length !== null}<span class="font-mono">{fmtLength(boat.length)}</span>{/if}
							<span class="font-mono text-cyan-100">{fmtPrice(boat.price)}</span>
						</div>
						{#if boat.priceResidual !== null && boat.priceResidual < 0}
							<AdminBadge tone="success">
								<Tag class="mr-0.5 inline h-2.5 w-2.5" />
								Below median
							</AdminBadge>
						{/if}
					</div>

					<p class="mt-1.5 text-[10px] text-cyan-300/50">
						Similarity {boat.similarityScore.toFixed(2)}
					</p>
				</li>
			{/each}
		</ul>
	</section>
{/if}
