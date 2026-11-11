<script lang="ts">
	import { Save, X, Loader2, AlertCircle } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import {
		AlertSubscriptionKind,
		parseCriteria,
		type AlertSubscription,
		type UpdateAlertSubscriptionRequest,
		type BoatWatchCriteria,
		type SavedSearchWatchCriteria,
		type SimilarBoatWatchCriteria,
		type DealWatchCriteria,
		type MarketWatchCriteria,
		type DreamBoatWatchCriteria
	} from '$lib/services/apiService';
	import { slide } from 'svelte/transition';
	import BoatWatchEditor from './editors/BoatWatchEditor.svelte';
	import SavedSearchWatchEditor from './editors/SavedSearchWatchEditor.svelte';
	import SimilarBoatWatchEditor from './editors/SimilarBoatWatchEditor.svelte';
	import DealWatchEditor from './editors/DealWatchEditor.svelte';
	import MarketWatchEditor from './editors/MarketWatchEditor.svelte';
	import DreamBoatWatchEditor from './editors/DreamBoatWatchEditor.svelte';

	interface Props {
		alert: AlertSubscription;
		onSave?: (alertId: number, updates: UpdateAlertSubscriptionRequest) => Promise<void>;
		onCancel?: () => void;
	}

	let { alert, onSave = async () => {}, onCancel = () => {} }: Props = $props();

	let alertId = $derived(alert.id);
	let prevAlertId = $state<number | undefined>(undefined);

	let name = $state('');
	let description = $state('');

	// Typed criteria drafts, one per Kind. We hydrate the one that matches
	// `alert.kind` from `alert.criteriaJson` when the alert id changes, and
	// the corresponding editor component mutates the draft in place via
	// `$bindable`. The initial snapshot lets us detect changes on save.
	let criteriaDraft = $state<Record<string, unknown> | null>(null);
	let initialCriteriaJson = $state<string>('');

	$effect(() => {
		if (alertId !== prevAlertId) {
			prevAlertId = alertId;
			name = alert.name || '';
			description = alert.description || '';
			const parsed = parseCriteria<Record<string, unknown>>(alert);
			criteriaDraft = parsed ? { ...parsed } : {};
			initialCriteriaJson = alert.criteriaJson ?? '';
		}
	});

	let saving = $state(false);
	let error = $state<string | null>(null);

	async function handleSave() {
		saving = true;
		error = null;
		try {
			const updates: UpdateAlertSubscriptionRequest = {};
			if (name !== (alert.name || '')) updates.name = name;
			if (description !== (alert.description || '')) updates.description = description;

			if (criteriaDraft && alert.kind !== AlertSubscriptionKind.System) {
				const nextJson = JSON.stringify(criteriaDraft);
				if (nextJson !== initialCriteriaJson) {
					updates.criteria = criteriaDraft;
				}
			}

			if (Object.keys(updates).length === 0) {
				onCancel();
				return;
			}

			await onSave(alert.id, updates);
			onCancel();
		} catch (e) {
			error = e instanceof Error ? e.message : 'Failed to save changes';
		} finally {
			saving = false;
		}
	}

	function handleKeydown(e: KeyboardEvent) {
		if (e.key === 'Escape') onCancel();
	}
</script>

<!-- svelte-ignore a11y_no_static_element_interactions -->
<div
	class="border-t border-neutral-200 dark:border-neutral-700 pt-4 mt-4"
	transition:slide={{ duration: 200 }}
	data-testid="inline-editor"
	onkeydown={handleKeydown}
>
	<div class="space-y-4">
		<div>
			<label
				for="edit-name-{alert.id}"
				class="block text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1"
			>
				Alert Name
			</label>
			<input
				id="edit-name-{alert.id}"
				type="text"
				bind:value={name}
				placeholder="Alert name"
				class="w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all"
				data-testid="edit-name"
			/>
		</div>

		<div>
			<label
				for="edit-description-{alert.id}"
				class="block text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-1"
			>
				Description
			</label>
			<textarea
				id="edit-description-{alert.id}"
				bind:value={description}
				rows="2"
				placeholder="Optional notes about this alert"
				class="w-full px-3 py-2 text-sm rounded-lg border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:ring-2 focus:ring-ocean-500/50 focus:border-ocean-500 transition-all resize-none"
				data-testid="edit-notes"
			></textarea>
		</div>

		{#if criteriaDraft && alert.kind !== AlertSubscriptionKind.System}
			<div
				class="pt-3 border-t border-neutral-200 dark:border-neutral-700"
				data-testid="edit-criteria"
			>
				<div
					class="text-xs uppercase tracking-wide font-semibold text-neutral-500 dark:text-neutral-400 mb-3"
				>
					Criteria
				</div>
				{#if alert.kind === AlertSubscriptionKind.BoatWatch}
					<BoatWatchEditor bind:criteria={criteriaDraft as BoatWatchCriteria} />
				{:else if alert.kind === AlertSubscriptionKind.SavedSearchWatch}
					<SavedSearchWatchEditor
						bind:criteria={criteriaDraft as SavedSearchWatchCriteria}
					/>
				{:else if alert.kind === AlertSubscriptionKind.SimilarBoatWatch}
					<SimilarBoatWatchEditor
						bind:criteria={criteriaDraft as unknown as SimilarBoatWatchCriteria}
						{alert}
					/>
				{:else if alert.kind === AlertSubscriptionKind.DealWatch}
					<DealWatchEditor
						bind:criteria={criteriaDraft as unknown as DealWatchCriteria}
					/>
				{:else if alert.kind === AlertSubscriptionKind.MarketWatch}
					<MarketWatchEditor
						bind:criteria={criteriaDraft as unknown as MarketWatchCriteria}
					/>
				{:else if alert.kind === AlertSubscriptionKind.DreamBoatWatch}
					<DreamBoatWatchEditor
						bind:criteria={criteriaDraft as unknown as DreamBoatWatchCriteria}
					/>
				{/if}
			</div>
		{/if}

		{#if error}
			<div class="flex items-center gap-2 text-sm text-red-600 dark:text-red-400">
				<AlertCircle class="w-4 h-4 shrink-0" />
				<span>{error}</span>
			</div>
		{/if}

		<div class="flex items-center justify-end gap-2 pt-2">
			<Button
				onclick={onCancel}
				variant="ghost"
				size="sm"
				icon={X}
				disabled={saving}
				data-testid="edit-cancel"
			>
				Cancel
			</Button>
			<Button
				onclick={handleSave}
				variant="primary"
				size="sm"
				icon={saving ? Loader2 : Save}
				disabled={saving}
				class="bg-ocean-600 hover:bg-ocean-700 text-white"
				data-testid="edit-save"
			>
				{saving ? 'Saving...' : 'Save Changes'}
			</Button>
		</div>
	</div>
</div>
