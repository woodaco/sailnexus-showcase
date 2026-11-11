<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import WatchedBoatCard from './WatchedBoatCard.svelte';
	import InlineAlertConfig from './InlineAlertConfig.svelte';
	import InlineAlertEditor from './InlineAlertEditor.svelte';
	import { Anchor } from '@lucide/svelte';
	import { fly } from 'svelte/transition';
	import type { AlertSubscription, UpdateAlertSubscriptionRequest } from '$lib/services/apiService';

	interface Props {
		alerts: AlertSubscription[];
		selectedIds: Set<number>;
		expandedEditId: number | null;
		onToggleSelect: (id: number) => void;
		onEdit: (alert: AlertSubscription) => void;
		onDelete: (alert: AlertSubscription) => void;
		onUpdate?: (alert: AlertSubscription) => void;
		onSaveEdit: (alertId: number, updates: UpdateAlertSubscriptionRequest) => Promise<void>;
		onCancelEdit: () => void;
	}

	let {
		alerts,
		selectedIds,
		expandedEditId,
		onToggleSelect,
		onEdit,
		onDelete,
		onUpdate,
		onSaveEdit,
		onCancelEdit
	}: Props = $props();

	let expanded = $state(false);
	let expandedConfigId = $state<number | null>(null);

	let displayedAlerts = $derived(expanded ? alerts : alerts.slice(0, 3));
	let hasMore = $derived(alerts.length > 3);

	function toggleConfig(alertId: number) {
		expandedConfigId = expandedConfigId === alertId ? null : alertId;
	}
</script>

<!--
	Tracked Boat Models section — shows NewListingForFavoritedModel (42)
	alerts created automatically when a user favorites a boat model (design,
	not listing). Each alert fires whenever a new listing matching that
	make/model is scraped, which is the whole point of favoriting a design
	(previously those favorites were dead bookmarks with no notification
	integration).

	Uses WatchedBoatCard because the visual affordances are identical to
	watched-boat alerts (mute dropdown, activity stats, settings/edit/delete).
	The only semantic difference is the header + empty state copy — the cards
	themselves render correctly because WatchedBoatCard already knows how to
	display alert type 42 via getAlertTypeText().
-->
<div data-testid="tracked-models-section">
	<!-- Section Header -->
	<div class="flex items-center justify-between mb-4">
		<h2 class="text-xl font-bold flex items-center gap-2 text-neutral-900 dark:text-white">
			<Anchor class="w-5 h-5" />
			Boat Models You're Tracking
			<Badge variant="secondary" class="text-xs">{alerts.length}</Badge>
		</h2>

		{#if hasMore}
			<button type="button"
				onclick={() => (expanded = !expanded)}
				class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline cursor-pointer"
				data-testid="show-all-tracked-models"
			>
				{expanded ? 'Show less' : `Show all ${alerts.length}`}
			</button>
		{/if}
	</div>

	<!-- Cards -->
	{#if alerts.length === 0}
		<div class="text-center py-12" aria-live="polite">
			<Anchor class="w-10 h-10 mx-auto mb-3 text-neutral-300 dark:text-neutral-600" />
			<p class="text-neutral-500 dark:text-neutral-400">
				No boat models being tracked yet. Favorite a boat design to get notified whenever a new listing of that model hits the market.
			</p>
		</div>
	{:else}
		<div class="space-y-4" aria-live="polite">
			{#each displayedAlerts as alert (alert.id)}
				<div transition:fly={{ y: 20, duration: 200 }}>
					<WatchedBoatCard
						{alert}
						selected={selectedIds.has(alert.id)}
						{onToggleSelect}
						{onEdit}
						{onDelete}
						onToggleConfig={toggleConfig}
					/>

					{#if expandedConfigId === alert.id}
						<div transition:fly={{ y: -10, duration: 200 }}>
							<InlineAlertConfig {alert} {onUpdate} />
						</div>
					{/if}

					{#if expandedEditId === alert.id}
						<InlineAlertEditor {alert} onSave={onSaveEdit} onCancel={onCancelEdit} />
					{/if}
				</div>
			{/each}
		</div>
	{/if}
</div>
