<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { formatPrice } from '$lib/utils/boat';
	import SavedSearchAlertCard from './SavedSearchAlertCard.svelte';
	import InlineAlertConfig from './InlineAlertConfig.svelte';
	import InlineAlertEditor from './InlineAlertEditor.svelte';
	import {
		Search,
		Edit,
		Trash2,
		CheckCircle,
		XCircle,
		CheckSquare,
		Square,
		Tag,
		DollarSign,
		MapPin,
		Ruler,
		Calendar,
		Settings
	} from '@lucide/svelte';
	import { fly } from 'svelte/transition';
	import {
		parseCriteria,
		type AlertSubscription,
		type UpdateAlertSubscriptionRequest,
		type SavedSearchWatchCriteria,
		type SavedSearchDto
	} from '$lib/services/apiService';

	interface Props {
		alerts: AlertSubscription[];
		savedSearches: SavedSearchDto[];
		selectedIds: Set<number>;
		expandedEditId: number | null;
		onToggleSelect: (id: number) => void;
		onEdit: (alert: AlertSubscription) => void;
		onDelete: (alert: AlertSubscription) => void;
		onUpdate?: (alert: AlertSubscription) => void;
		onSaveEdit: (alertId: number, updates: UpdateAlertSubscriptionRequest) => Promise<void>;
		onCancelEdit: () => void;
		onToggleSavedSearchAlert: (search: SavedSearchDto) => void;
		onRunSavedSearch: (search: SavedSearchDto) => void;
		onUpdateFrequency: (search: SavedSearchDto, frequency: string) => void;
	}

	let {
		alerts,
		savedSearches,
		selectedIds,
		expandedEditId,
		onToggleSelect,
		onEdit,
		onDelete,
		onUpdate,
		onSaveEdit,
		onCancelEdit,
		onToggleSavedSearchAlert,
		onRunSavedSearch,
		onUpdateFrequency
	}: Props = $props();

	let expanded = $state(false);
	let expandedConfigId = $state<number | null>(null);

	let totalCount = $derived(alerts.length + savedSearches.length);
	let displayedAlerts = $derived.by(() => {
		if (expanded) return alerts;
		// Cap alerts at 2 when saved searches exist, to guarantee at least 1 search slot
		const maxAlerts = savedSearches.length > 0 ? Math.min(3, Math.max(2, 3 - 1)) : 3;
		return alerts.slice(0, maxAlerts);
	});
	let displayedSearches = $derived.by(() => {
		if (expanded) return savedSearches;
		if (savedSearches.length === 0) return [];
		// Guarantee at least 1 slot for saved searches when they exist
		const alertSlots = Math.min(alerts.length, 2);
		const remainingSlots = Math.max(1, 3 - alertSlots);
		return savedSearches.slice(0, remainingSlots);
	});
	let totalDisplayed = $derived(displayedAlerts.length + displayedSearches.length);
	let hasMore = $derived(totalCount > 3);

	function toggleConfig(alertId: number) {
		if (expandedConfigId === alertId) {
			expandedConfigId = null;
		} else {
			expandedConfigId = alertId;
		}
	}

	function getCriteriaBadges(alert: AlertSubscription): Array<{ label: string; value: string }> {
		const c = parseCriteria<SavedSearchWatchCriteria>(alert);
		if (!c) return [];
		const badges: Array<{ label: string; value: string }> = [];
		const makesModels = [...(c.makes ?? []), ...(c.models ?? [])].filter(Boolean);
		if (makesModels.length > 0) {
			badges.push({ label: 'Boat', value: makesModels.slice(0, 3).join(', ') });
		}
		if (c.locations && c.locations.length > 0) {
			badges.push({ label: 'Location', value: c.locations.slice(0, 2).join(', ') });
		}
		if (c.maxPrice) {
			badges.push({ label: 'Max Price', value: formatPrice(c.maxPrice) });
		}
		if (c.minLength || c.maxLength) {
			badges.push({
				label: 'Length',
				value: `${c.minLength || 0}-${c.maxLength || '\u221E'} ft`
			});
		}
		if (c.minYear || c.maxYear) {
			badges.push({
				label: 'Year',
				value: `${c.minYear || '1900'}-${c.maxYear || 'Now'}`
			});
		}
		return badges;
	}

	function getDisplayName(alert: AlertSubscription): string {
		return alert.name || alert.kindLabel || 'Search Alert';
	}
</script>

<div data-testid="saved-searches-section">
	<!-- Section Header -->
	<div class="flex items-center justify-between mb-4">
		<h2 class="text-xl font-bold flex items-center gap-2 text-neutral-900 dark:text-white">
			<Search class="w-5 h-5" />
			Saved Searches
			<Badge variant="secondary" class="text-xs">{totalCount}</Badge>
		</h2>

		{#if hasMore}
			<button type="button"
				onclick={() => (expanded = !expanded)}
				class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline cursor-pointer"
				data-testid="show-all-searches"
			>
				{expanded ? 'Show less' : `Show all ${totalCount}`}
			</button>
		{/if}
	</div>

	{#if totalCount === 0}
		<!-- Empty State -->
		<div class="text-center py-12" aria-live="polite">
			<Search class="w-10 h-10 mx-auto mb-3 text-neutral-300 dark:text-neutral-600" />
			<p class="text-neutral-500 dark:text-neutral-400">
				Save a search from the boats page to get notified of new matches.
			</p>
		</div>
	{:else}
		<!-- Search Alerts (from PriceAlert with criteria) -->
		{#if displayedAlerts.length > 0}
			<div class="space-y-4">
				{#each displayedAlerts as alert (alert.id)}
					{@const badges = getCriteriaBadges(alert)}
					{@const isPaused = !!(alert.pausedUntil && new Date(alert.pausedUntil).getTime() > Date.now())}
					<div transition:fly={{ y: 20, duration: 200 }}>
						<div
							data-testid="alert-item"
							data-alert-id={alert.id}
							class="bg-card dark:bg-neutral-900 rounded-xl shadow-depth-1 hover:shadow-depth-2 hover:-translate-y-0.5 transition-all duration-300 border border-border dark:border-neutral-800 overflow-hidden group"
						>
							<div class="p-6">
								<div class="flex flex-col lg:flex-row lg:items-start justify-between gap-4">
									<div class="flex-1">
										<div class="flex items-start gap-4">
											<!-- Selection Checkbox -->
											<button type="button"
												onclick={() => onToggleSelect(alert.id)}
												class="mt-1 shrink-0"
												aria-label={selectedIds.has(alert.id)
													? `Deselect alert ${getDisplayName(alert)}`
													: `Select alert ${getDisplayName(alert)}`}
												aria-pressed={selectedIds.has(alert.id)}
											>
												{#if selectedIds.has(alert.id)}
													<CheckSquare class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
												{:else}
													<Square class="w-5 h-5 text-neutral-400 hover:text-ocean-500" />
												{/if}
											</button>

											<!-- Icon Container -->
											<div class="p-3 bg-gradient-to-br from-emerald-100 to-teal-100 dark:from-emerald-900 dark:to-teal-900 rounded-xl group-hover:scale-110 transition-transform">
												<Search class="w-6 h-6 text-emerald-600 dark:text-emerald-400" />
											</div>

											<!-- Title, Status, Badges -->
											<div class="flex-1 min-w-0">
												<div class="flex items-center gap-3 flex-wrap">
													<h3 class="text-lg font-semibold text-neutral-900 dark:text-white truncate">
														{getDisplayName(alert)}
													</h3>
													<Badge
														variant={isPaused ? 'secondary' : 'default'}
														class="shrink-0 hover:scale-105 transition-transform duration-200"
													>
														<span>
															{#if isPaused}
																<XCircle class="w-3 h-3 mr-1 inline" />
																Paused
															{:else}
																<CheckCircle class="w-3 h-3 mr-1 inline" />
																Active
															{/if}
														</span>
													</Badge>
													{#if alert.matchCount > 0}
														<span class="text-xs text-neutral-500 dark:text-neutral-400">
															{alert.matchCount} match{alert.matchCount === 1 ? '' : 'es'}
														</span>
													{/if}
												</div>

												<!-- Criteria Badges -->
												{#if badges.length > 0}
													<div class="flex flex-wrap gap-1.5 mt-2">
														{#each badges as badge}
															<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-neutral-100 dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300">
																{#if badge.label === 'Boat'}
																	<Tag class="w-3 h-3" />
																{:else if badge.label === 'Location'}
																	<MapPin class="w-3 h-3" />
																{:else if badge.label === 'Max Price'}
																	<DollarSign class="w-3 h-3" />
																{:else if badge.label === 'Length'}
																	<Ruler class="w-3 h-3" />
																{:else if badge.label === 'Year'}
																	<Calendar class="w-3 h-3" />
																{/if}
																{badge.value}
															</span>
														{/each}
													</div>
												{:else}
													<p class="text-xs text-neutral-500 dark:text-neutral-400 italic mt-2">
														No criteria specified -- matches all listings
													</p>
												{/if}
											</div>
										</div>
									</div>

									<!-- Actions -->
									<div class="flex items-center gap-2 lg:flex-col">
										<Button
											onclick={() => toggleConfig(alert.id)}
											variant="outline"
											size="sm"
											icon={Settings}
											data-testid="config-alert-btn"
											class="flex-1 lg:flex-none lg:w-full active:scale-[0.97] transition-transform duration-150 {expandedConfigId === alert.id ? 'bg-ocean-50 dark:bg-ocean-900/30 border-ocean-300 dark:border-ocean-700' : ''}"
										>
											<span class="lg:hidden xl:inline">Config</span>
										</Button>
										<Button
											onclick={() => onEdit(alert)}
											variant="outline"
											size="sm"
											icon={Edit}
											class="flex-1 lg:flex-none lg:w-full active:scale-[0.97] transition-transform duration-150"
											data-testid="edit-alert-btn"
										>
											<span class="lg:hidden xl:inline">Edit</span>
										</Button>
										<Button
											onclick={() => onDelete(alert)}
											variant="outline"
											size="sm"
											icon={Trash2}
											class="flex-1 lg:flex-none lg:w-full text-red-500 border-red-200 hover:bg-red-50 dark:border-red-800 dark:hover:bg-red-950 active:scale-[0.97] transition-transform duration-150"
											data-testid="delete-alert-btn"
										>
											<span class="lg:hidden xl:inline">Delete</span>
										</Button>
									</div>
								</div>
							</div>
						</div>

						<!-- Expandable InlineAlertConfig -->
						{#if expandedConfigId === alert.id}
							<div transition:fly={{ y: -10, duration: 200 }}>
								<InlineAlertConfig
									{alert}
									{onUpdate}
								/>
							</div>
						{/if}

						<!-- Expandable InlineAlertEditor -->
						{#if expandedEditId === alert.id}
							<InlineAlertEditor {alert} onSave={onSaveEdit} onCancel={onCancelEdit} />
						{/if}
					</div>
				{/each}
			</div>
		{/if}

		<!-- Saved Searches (from SavedSearch entity) -->
		{#if displayedSearches.length > 0}
			{#if displayedAlerts.length > 0}
				<div class="mt-8 mb-4">
					<h3 class="text-sm font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">
						Saved Searches
					</h3>
				</div>
			{/if}
			<div class="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
				{#each displayedSearches as search (search.id)}
					<div transition:fly={{ y: 20, duration: 200 }}>
						<SavedSearchAlertCard
							{search}
							onToggleAlert={onToggleSavedSearchAlert}
							onRunSearch={onRunSavedSearch}
							onUpdateFrequency={onUpdateFrequency}
						/>
					</div>
				{/each}
			</div>
		{/if}
	{/if}
</div>
